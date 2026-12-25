using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed partial class Shell
{
    private void AttachDrop()
    {
        DragDrop.SetAllowDrop(this,true);
        AddHandler(DragDrop.DragOverEvent,(_,e)=>
        {
            if(!e.DataTransfer.Contains(DataFormat.File))return;
            e.DragEffects=DragDropEffects.Copy;e.Handled=true;
        },RoutingStrategies.Tunnel|RoutingStrategies.Bubble,true);
        AddHandler(DragDrop.DropEvent,(_,e)=>
        {
            if(!e.DataTransfer.Contains(DataFormat.File))return;
            if(e.Handled)return;
            e.DragEffects=DragDropEffects.Copy;e.Handled=true;
            var paths=e.DataTransfer.TryGetFiles()?.Select(x=>x.TryGetLocalPath()).OfType<string>().ToArray()??[];
            if(paths.Length==1 && paths[0].EndsWith(".atrament",StringComparison.OrdinalIgnoreCase))Pick("importWorkspace",null,paths[0]);
            else Dispatcher.UIThread.Post(()=>ImportPaths(paths));
        },RoutingStrategies.Tunnel|RoutingStrategies.Bubble,true);
    }

    private async void PickDocuments(bool folders)
    {
        try
        {
            IReadOnlyList<IStorageItem> picked=folders
                ?await StorageProvider.OpenFolderPickerAsync(new(){AllowMultiple=true,Title=t["importDir"]})
                :await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=true,Title=t["importMany"]});
            ImportPaths(picked.Select(x=>x.TryGetLocalPath()).OfType<string>().ToArray());
        }
        catch(Exception ex){Error(ex.Message);}
    }

    private static IEnumerable<(string Path,string Root)> ExpandFiles(string[] paths)
    {
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var path in paths)
        {
            if(!Directory.Exists(path))
            {
                if(seen.Add(path))yield return (path,"");
                continue;
            }
            var options=new EnumerationOptions {RecurseSubdirectories=true,IgnoreInaccessible=false,AttributesToSkip=FileAttributes.ReparsePoint};
            foreach(var file in Directory.EnumerateFiles(path,"*",options))
                if(seen.Add(file))yield return (file,path);
        }
    }

    private static string SuggestedWorkspace(string[] paths)
    {
        var first=paths[0];
        var name=paths.Length>1?"Atrament":Directory.Exists(first)
            ?Path.GetFileName(Path.TrimEndingDirectorySeparator(first)):Path.GetFileNameWithoutExtension(first);
        if(string.IsNullOrWhiteSpace(name))name="Atrament";
        var path=Path.Combine(Preferences.Folder,name+".atrament");
        for(int i=2;File.Exists(path) || Directory.Exists(path);i++)
            path=Path.Combine(Preferences.Folder,$"{name} ({i}).atrament");
        return path;
    }

    private string ImportDestination(string? input)
    {
        var path=input?.Trim().Trim('"')??"";
        if(!Path.IsPathFullyQualified(path) || Directory.Exists(path) || string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(path)))
            throw new InvalidDataException(t["invalidDestination"]);
        if(!path.EndsWith(".atrament",StringComparison.OrdinalIgnoreCase))path+=".atrament";
        path=Path.GetFullPath(path);
        if(!Directory.Exists(Path.GetDirectoryName(path)))throw new DirectoryNotFoundException(t["invalidDestination"]);
        if(File.Exists(path) || Directory.Exists(path))throw new IOException(t["exists"]);
        return path;
    }

    private async void ImportPaths(string[] paths)
    {
        if(paths.Length==0 || !Flush())return;
        try
        {
            var active=work;
            var inputs=await Task.Run(()=>ExpandFiles(paths).Take(5001).ToArray());
            if(!IsVisible || work!=active || !Flush())return;
            if(inputs.Length==0 || inputs.Length>5000){Error(t[inputs.Length==0?"none":"tooMany08"]);return;}
            var window=new Window {Title=t["importMany"],Width=590,Height=550,MinWidth=420,MinHeight=360,
                Background=Paper,RequestedThemeVariant=RequestedThemeVariant,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var mode=Choices([t["convert08"],t["attach08"]]);
            var output=new TextBox {IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Text=string.Join("\n",inputs.Select(x=>x.Path))};
            var create=active==null;
            var destination=new TextBox {Name="ImportDestination",Text=create?SuggestedWorkspace(paths):"",TextWrapping=TextWrapping.Wrap};
            var browse=ActionButton(t["chooseFolder"],()=>{},"workspace");
            var location=Input("destination08",GridOf("*,Auto","Auto",(destination,0,0),(browse,1,0)));
            location.IsVisible=create;
            var run=ActionButton(t[create?"saveImport":"import08"],()=>{},primary:true);
            CancellationTokenSource? cancelImport=null;
            var close=ActionButton(t["cancel"],()=>{ if(cancelImport!=null)cancelImport.Cancel(); else window.Close(); });
            var caption=Label(t["choose08"],13,Muted);caption.TextWrapping=TextWrapping.Wrap;
            caption.TextTrimming=TextTrimming.None;
            var feedback=Label("",13,Accent);
            feedback.TextWrapping=TextWrapping.Wrap;feedback.TextTrimming=TextTrimming.None;
            feedback.Name="ImportFeedback";
            browse.Click+=async (_,_)=>
            {
                try
                {
                    var folder=(await window.StorageProvider.OpenFolderPickerAsync(new(){Title=t["chooseFolder"]})).FirstOrDefault();
                    if(folder==null)return;
                    if(folder.TryGetLocalPath() is not string path)throw new InvalidDataException(t["invalidDestination"]);
                    var name=Path.GetFileName(destination.Text?.Trim());
                    if(string.IsNullOrWhiteSpace(name))name=Path.GetFileName(SuggestedWorkspace(paths));
                    destination.Text=Path.Combine(path,name);
                    feedback.Text="";
                }
                catch(Exception ex){feedback.Text=ex.Message;}
            };
            bool busy=false;
            window.Closing+=(_,e)=>e.Cancel=busy;
            window.Content=new Border {Padding=new Thickness(20),Child=GridOf("*","Auto,52,Auto,Auto,*,52",(caption,0,0),(mode,0,1),(location,0,2),(feedback,0,3),(output,0,4),(Row(close,run),0,5))};
            run.Click+=async (_,_)=>
            {
                if(busy)return;
                busy=true;run.IsEnabled=mode.IsEnabled=location.IsEnabled=false;
                cancelImport=new CancellationTokenSource();
                feedback.Text="";
                string? temporary=null;
                Workspace? staged=null;
                var target=active;
                Page? imported=null;
                var importedPages=new List<Page>();
                var reports=new List<string>();
                var folders=new Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);
                Guid? Parent(string file,string root)
                {
                    if(root=="")return null;
                    var directory=Path.GetDirectoryName(file)!;
                    if(folders.TryGetValue(directory,out var id))return id;
                    var parent=directory.Equals(root.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase) ||
                        directory.Equals(root,StringComparison.OrdinalIgnoreCase)?null:Parent(directory,root);
                    return folders[directory]=target!.Save(Page.New() with {Title=Path.GetFileName(directory),Folder=true,Parent=parent}).Id;
                }
                try
                {
                    string? path=null;
                    if(create)
                    {
                        path=ImportDestination(destination.Text);
                        destination.Text=path;
                        var stagingPath=Path.Combine(Path.GetDirectoryName(path)!,Guid.NewGuid().ToString("N")+".tmp");
                        staged=Workspace.Create(stagingPath,Path.GetFileNameWithoutExtension(path));
                        temporary=stagingPath;
                        target=staged;
                        feedback.Text=t["savingImport"];
                    }
                    var attach=mode.SelectedIndex==1;
                    int count=0,attempted=0;
                    foreach(var (file,root) in inputs)
                    {
                        if(cancelImport.IsCancellationRequested){reports.Add(L("İçe aktarma kullanıcı tarafından durduruldu.","Import cancelled by user."));break;}
                        var name=Path.GetFileName(file);
                        caption.Text=(++attempted)+" / "+inputs.Length+"  ·  "+name;
                        try
                        {
                            var (converted,rawBytes)=await Task.Run(()=>
                            {
                                using var input=File.OpenRead(file);
                                if(input.Length>Workspace.MaxAssetBytes)throw new InvalidDataException(t["size"]);
                                var bytes=new byte[input.Length];input.ReadExactly(bytes);
                                return (NativeImport.Read(name,bytes,attach),bytes);
                            });
                            var fresh=Page.New() with {Title=Path.GetFileNameWithoutExtension(name),Parent=Parent(file,root),Blocks=converted.Content.Blocks};
                            imported=target!.Import(fresh,converted.Content);
                            importedPages.Add(imported);
                            if(name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase) && imported.Blocks.FirstOrDefault(b=>b.Asset!=null)?.Asset is string pdfHash)
                                IndexPdfAsset(target,pdfHash,rawBytes);
                            var notes=converted.Warnings.Select(k=>k.Contains('#')?k:t[k]);
                            reports.Add(name+"  ·  "+(converted.Warnings.Count==0?"✓":string.Join(" ",notes)));
                            count++;
                        }
                        catch(Exception ex){reports.Add(t["skip08"]+"  ·  "+file+"  ·  "+ex.Message);}
                    }
                    // Second pass: resolve Obsidian [[wikilinks]] across imported and existing pages.
                    if(importedPages.Count>0 && !attach)
                    {
                        var titleMap=new Dictionary<string,Guid>(StringComparer.OrdinalIgnoreCase);
                        foreach(var info in target!.List())
                            if(!string.IsNullOrWhiteSpace(info.Title) && !titleMap.ContainsKey(info.Title))
                                titleMap[info.Title]=info.Id;
                        foreach(var p in importedPages)
                        {
                            var updatedBlocks=p.Blocks.Select(b=>HubInterchange.ResolveWikiLinks(b,titleMap,p.Id)).ToArray();
                            if(!updatedBlocks.SequenceEqual(p.Blocks))
                            {
                                var savedLinked=target.Save(p with {Blocks=updatedBlocks});
                                if(imported?.Id==savedLinked.Id) imported=savedLinked;
                            }
                        }
                    }
                    caption.Text=t["report08"]+"  ·  "+count+" / "+inputs.Length;
                    output.Text=string.Join("\n\n",reports);
                    if(imported==null)
                    {
                        feedback.Text=t["noneImported"];
                        return;
                    }
                    if(create)
                    {
                        staged!.Dispose();staged=null;
                        File.Move(temporary!,path!,overwrite:false);
                        temporary=null;
                        work=Workspace.Open(path!);
                        LoadSession();
                    }
                    page=imported;
                    close.Content=t["close"];run.IsVisible=mode.IsVisible=location.IsVisible=false;
                    feedback.Text=t["saved"]+" · "+work!.FilePath;
                    folded.Clear();view=View.Pages;lastTree=null;
                    Remember();Draw();
                    if(create && !cancelImport.IsCancellationRequested && count==inputs.Length && reports.All(r=>r.EndsWith("✓",StringComparison.Ordinal)))
                    {
                        busy=false;window.Close();
                    }
                }
                catch(Exception ex){feedback.Text=t["error"]+" · "+ex.Message;}
                finally
                {
                    cancelImport?.Dispose();cancelImport=null;
                    busy=false;run.IsEnabled=mode.IsEnabled=close.IsEnabled=location.IsEnabled=true;
                    staged?.Dispose();
                    if(temporary!=null)Guard(()=>File.Delete(temporary));
                }
            };
            await window.ShowDialog(this);
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
