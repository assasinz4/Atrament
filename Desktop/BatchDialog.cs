using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed partial class Shell
{
    private BatchPlan? reverseBatch;

    private void BatchUndo()
    {
        if (work==null || reverseBatch==null || !Flush()) return;
        work.CommitBatch(reverseBatch);
        var changes=reverseBatch;
        reverseBatch=null;
        AfterBatch(changes);
    }

    private void AfterBatch(BatchPlan plan)
    {
        foreach (var edit in plan.Changes.Where(x=>x.World==work!.Space))
        {
            var id=edit.Before.Id;
            histories.Remove(id);
            if (page?.Id==id) page=work!.Load(id);
            if (tabs.ContainsKey(id)) tabs[id]=edit.After.Title;
        }
        Draw();
    }

    private async void BatchDialog()
    {
        if(work==null || !Flush()) return;
        try
        {
            var dialog=new Window {Title=BatchCommandName(),Width=960,Height=680,MinHeight=480,MinWidth=750,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,RequestedThemeVariant=RequestedThemeVariant,Background=Paper};
            var operations=new[]{"replace","shared","categories","canon","kind","epub","zip"};
            var op=Choices(operations.Select(x=>t[x]));
            var every=new CheckBox {Content=t["everyWorld"]};
            var selectAll=new CheckBox {Content=t["selectAll"]};
            var pages=new StackPanel {Spacing=2};
            var pagesById=new Dictionary<Guid,Page>();
            var checks=new Dictionary<Guid,CheckBox>();
            var find=Box();find.Name="Find";find.PlaceholderText=t["find"];
            var value=Box();value.Name="Replacement";value.PlaceholderText=t["newValue"];
            var field=Choices([], -1);
            var output=new TextBox {IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,FontSize=14};
            var notice=Label("",13,Accent);
            var run=ActionButton(t["apply"],()=>{},primary:true);
            var preview=ActionButton(t["preview"],()=>{});
            BatchPlan? pending=null;
            var matches=new StackPanel();
            var hitList=new ScrollViewer {Content=matches,MaxHeight=160};
            var excluded=new HashSet<(Guid,Guid,int)>();
            var fields=new StackPanel {Spacing=10,Children={op,find,field,value}};
            List<Page> Selected()=>checks.Where(x=>x.Value.IsChecked==true).Select(x=>pagesById[x.Key]).ToList();
            void Invalidate()
            {
                pending=null;
                matches.Children.Clear();excluded.Clear();
                run.IsEnabled=false;
                notice.Text="";
                output.Text="";
            }
            bool loading=false;
            void Selection()
            {
                if (loading) return;
                Invalidate();
                var names=Batch.Shared(Selected()).ToArray();
                field.ItemsSource=names;
                field.SelectedIndex=names.Length==0 ? -1 : 0;
                field.PlaceholderText=t["noShared"];
            }
            void Populate()
            {
                loading=true;
                selectAll.IsChecked=false;
                pages.Children.Clear(); pagesById.Clear(); checks.Clear();
                var names=work.Worlds().ToDictionary(x=>x.Id,x=>x.Name==""?t["primary"]:x.Name);
                foreach(var (world,doc) in work.ActiveDocuments(every.IsChecked==true))
                {
                    var caption=(every.IsChecked==true?names[world]+"  /  ":"")+DisplayName(doc.Title);
                    var box=new CheckBox {Content=Label(caption),IsChecked=false};
                    ToolTip.SetTip(box,caption);
                    box.IsCheckedChanged+=(_,_)=>Selection();
                    pages.Children.Add(box);checks[doc.Id]=box;pagesById[doc.Id]=doc;
                }
                loading=false;Selection();
            }
            void Mode()
            {
                find.IsVisible=op.SelectedIndex==0;
                field.IsVisible=op.SelectedIndex==1;
                value.IsVisible=op.SelectedIndex<5;
                run.Content=t[op.SelectedIndex>=5?"extract":"apply"];
                Invalidate();
            }
            op.SelectionChanged+=(_,_)=>Mode();
            field.SelectionChanged+=(_,_)=>Invalidate();
            find.TextChanging+=(_,_)=>Invalidate();
            value.TextChanging+=(_,_)=>Invalidate();
            every.IsCheckedChanged+=(_,_)=>Populate();
            selectAll.IsCheckedChanged+=(_,_)=>
            {
                if(loading) return;
                loading=true;
                foreach(var box in checks.Values) box.IsChecked=selectAll.IsChecked;
                loading=false;Selection();
            };
            preview.Click+=(_,_)=>
            {
                try
                {
                    Invalidate();
                    var selected=Selected();
                    if(selected.Count==0) {notice.Text=t["choosePages"];return;}
                    if(op.SelectedIndex>=5)
                    {
                        output.Text=t["bookNote"]+"\n\n"+string.Join("\n",selected.OrderBy(p=>p.Info.World?.Order??0).ThenBy(p=>p.Title)
                            .Select(p=>DisplayName(p.Title)+"  ·  "+p.Blocks.Count+" "+t["blocks"]));
                        run.IsEnabled=true;return;
                    }
                    var change=value.Text??"";
                    if (op.SelectedIndex==1 && field.SelectedItem==null) { notice.Text=t["noShared"];return; }
                    Page Edit(Page p)=>op.SelectedIndex switch
                    {
                        0=>Batch.Replace(p,find.Text??"",change,(block,pos)=>!excluded.Contains((p.Id,block,pos))),
                        1=>Batch.Set(p,(string)field.SelectedItem!,change),
                        2=>p with {Data=p.Info with {Categories=change}},
                        3=>p with {Data=p.Info with {Canon=change}},
                        4=>p with {Data=p.Info with {Kind=change}},
                        _=>throw new InvalidOperationException()
                    };
                    void Rebuild()
                    {
                        pending=work.PreviewBatch(selected.Select(p=>p.Id).ToHashSet(),Edit,every.IsChecked==true);
                        output.Text=string.Join("\n",pending.Changes.Select(c=>DisplayName(c.Before.Title)+"\n"+Batch.Diff(c.Before,c.After)));
                        notice.Text=pending.Changes.Count+" "+t["changedPages"];
                        run.IsEnabled=pending.Changes.Count>0;
                    }
                    if(op.SelectedIndex==0)
                    {
                        if(string.IsNullOrEmpty(find.Text)){notice.Text=t["find"];return;}
                        foreach(var doc in selected.Where(x=>!x.ReadOnly))
                        foreach(var hit in Batch.Matches(doc,find.Text))
                        {
                            var item=new CheckBox {Content=Label(DisplayName(doc.Title)+" · "+hit.Context,13),IsChecked=true};
                            item.IsCheckedChanged+=(_,_)=>Guard(()=>
                            {
                                var key=(hit.Page,hit.Block,hit.Start);
                                if(item.IsChecked==true) excluded.Remove(key); else excluded.Add(key);
                                Rebuild();
                            });
                            matches.Children.Add(item);
                        }
                    }
                    Rebuild();
                }
                catch(Exception ex){output.Text=ex.Message;}
            };
            run.Click+=async (_,_)=>
            {
                try
                {
                    if (!run.IsEnabled) return;
                    if(op.SelectedIndex>=5)
                    {
                        var epub=op.SelectedIndex==5;
                        var chosen=Selected();
                        var file=await dialog.StorageProvider.SaveFilePickerAsync(new()
                        { Title=t["extract"],SuggestedFileName=epub?"Atrament.epub":"Atrament.zip",DefaultExtension=epub?"epub":"zip" });
                        if(file?.TryGetLocalPath() is not string path) return;
                        BookExport.Write(path,chosen,work.Name,prefs.Language,epub);
                    }
                    else
                    {
                        if (pending==null) return;
                        reverseBatch=work.CommitBatch(pending);
                        AfterBatch(pending);
                    }
                    dialog.Close();
                }
                catch(Exception ex){output.Text=ex.Message;}
            };
            var choices=GridOf("*","Auto,Auto,*",(every,0,0),(selectAll,0,1),(new ScrollViewer {Content=pages},0,2));
            var controls=Row(preview,run,ActionButton(t["cancel"],()=>dialog.Close()));
            var actions=GridOf("*","Auto,Auto,*,34,Auto",(fields,0,0),(hitList,0,1),(output,0,2),(notice,0,3),(controls,0,4));
            actions.RowSpacing=10;
            var shell=GridOf("270,24,*","*",(choices,0,0),(actions,2,0));
            dialog.Content=new Border {Background=Paper,Padding=new Thickness(24),Child=shell};
            Populate();Mode();
            await dialog.ShowDialog(this);
        }
        catch(Exception ex) { Error(ex.Message); }
    }
}
