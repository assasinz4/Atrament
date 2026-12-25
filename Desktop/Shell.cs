using Avalonia.Input;
using Avalonia.Platform.Storage;
using System.Globalization;

namespace Atrament;

internal sealed partial class Shell : Window
{
    private Workspace? work;
    private Page? page;
    private Preferences prefs = new();
    private Words t = new("tr");
    private View view;
    private bool collapsed, dirty, ready, applyingSettings;
    private readonly DispatcherTimer autosave = new() { Interval=TimeSpan.FromMilliseconds(400) };
    private TextBlock status = new(), stats = new(), message = new();
    private Border banner = new();
    private TextBox search = new();
    private StackPanel links = new();
    private ContentControl editor = new();

    public Shell(string? path)
    {
        AttachDrop();
        InstallStudio();
        AddHandler(KeyDownEvent,StudioKeys,Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Title="Atrament";
        Width=1150; Height=760; MinWidth=830; MinHeight=540;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        autosave.Tick += (_,_) => Flush();
        Activated+=(_,_)=>Guard(()=>{if(panes!=null) RefreshFromPanes();CheckSources();});
        AddHandler(KeyDownEvent,EditorKeys,Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Closing += (_,e) => e.Cancel=!Flush() || !ClosePanes();
        Closed += (_,_) => { checking?.Cancel(); SaveSession(); Remember(); ResetMap(); work?.Dispose(); };
        AddHandler(KeyDownEvent,(_,e)=>
        {
            if(work==null) return;
            int navigation=HistoryShortcut(e);
            if(navigation!=0)
                Guard(()=>Navigate(trailIndex+navigation));
            else if(e.Key==Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control) && (tabs.Count>0 || MapDocked))
            {
                var ids=TabIds.ToList();
                var i=ids.FindIndex(x=>x==CurrentTab);
                Guard(()=>OpenTab(ids[(i+ids.Count+(e.KeyModifiers.HasFlag(KeyModifiers.Shift)?-1:1))%ids.Count]));
            }
            else return;
            e.Handled=true;
        },Avalonia.Interactivity.RoutingStrategies.Tunnel);
        KeyDown += (_,e) =>
        {
            if ((focusMode && e.Key==Key.Escape))
            { ToggleFocus();e.Handled=true;return; }
            if (e.KeyModifiers!=PrimaryModifier) return;
            switch(e.Key)
            {

                case Key.J when work!=null && Enabled(Modules.Atlas): Guard(AtlasMenuAction); break;
                case Key.Q when !OperatingSystem.IsMacOS() && work!=null && Enabled(Modules.Atlas): Guard(Capture); break;
                case Key.W when MapActive: Guard(CloseMap); break;
                case Key.W when page!=null:
                    if (focusMode) ToggleFocus();
                    Guard(()=>CloseTab(page.Id)); break;

                case Key.O: Pick("open"); break;
                case Key.OemComma when OperatingSystem.IsMacOS(): Guard(()=>OpenInterfaceGallery()); break;
                default: return;
            }
            e.Handled=true;
        };
        Opened += async (_,_) =>
        {
            var firstLaunch=!Preferences.Exists;
            var errors = new List<string>();
            try { prefs=Preferences.Read(); }
            catch(Exception ex) { errors.Add(ex.Message); }
            inspectorOpen=prefs.Inspector;
            collapsed=prefs.Collapsed;
            sidebarWidth=Math.Clamp(prefs.SidebarWidth,216,360);
            ApplySettings();
            try
            {
                var deepLink = ParseDeepLink(path);
                var openPath = deepLink != null ? (deepLink.FilePath ?? prefs.Path) : path;
                if(openPath!=null || deepLink!=null || !prefs.StartHome)
                {
                    var target=openPath ?? prefs.Path ?? Path.Combine(Preferences.Folder,"Atrament.atrament");
                    var first=path==null && prefs.Path==null && !File.Exists(target);
                    work=first ? Workspace.Create(target,t["personal"]) : await OpenWorkspace(target);
                    if(work!=null)
                    {
                        if(deepLink?.World is string wId && work.Worlds().Any(w=>w.Id==wId) && work.Space!=wId)
                            work.SwitchWorld(wId);
                        if(first)page=work.Save(Page.New());
                        else if(deepLink?.PageId is Guid linkPageId)
                        {
                            try { page=work.Load(work.ResolveId(linkPageId)); }
                            catch { SelectInitial(); }
                        }
                        else SelectInitial();
                        LoadSession();
                        if(deepLink?.PageId is Guid targetId && page?.Id==work.ResolveId(targetId))
                            OpenTab(page.Id);
                    }
                }
            }
            catch(Exception ex) { errors.Add(ex.Message); }
            ready=true;
            Draw();
            if (errors.Count>0) Error(string.Join("\n",errors));
            else Remember();
            if(firstLaunch && path==null && work==null)OpenInterfaceGallery(firstLaunch:true);
            CheckAtStartup();
        };
        ActualThemeVariantChanged += (_,_) =>
        {
            if(ready && !applyingSettings && prefs.Theme=="system")
                Dispatcher.UIThread.Post(()=>{
                    if(ActualThemeVariant!=drawnTheme)RedrawAppearance();
                });
        };
        if(Application.Current?.PlatformSettings is {} platform)
        {
            var contrast=platform.GetColorValues().ContrastPreference;
            void ColorsChanged(object? sender,Avalonia.Platform.PlatformColorValues values)
            {
                if(contrast==values.ContrastPreference)return;
                contrast=values.ContrastPreference;
                if(ready)Dispatcher.UIThread.Post(RedrawAppearance);
            }
            platform.ColorValuesChanged+=ColorsChanged;
            Closed+=(_,_)=>platform.ColorValuesChanged-=ColorsChanged;
        }
    }

    private void SelectInitial()
    {
        var list=work!.List();
        var selected=list.FirstOrDefault(x=>x.Id==prefs.LastPage) ?? list.FirstOrDefault();
        page=selected==null ? null : work.Load(selected.Id);
    }

    private void ApplySettings()
    {
        t=new Words(prefs.Language);
        CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(prefs.Language=="tr" ? "tr-TR" : "en-US");
        applyingSettings=true;
        try
        {
            RequestedThemeVariant=prefs.Theme switch
            {
                "light"=>ThemeVariant.Light, "dark"=>ThemeVariant.Dark, _=>ThemeVariant.Default
            };
        }
        finally { applyingSettings=false; }
    }

    private void SetPrefs(Preferences next,EditorView? snapshot=null)
    {
        if (!Flush()) return;
        snapshot??=pendingEditorView??CaptureEditorView();
        pendingEditorView=snapshot;
        if(next.Theme!=prefs.Theme || next.Interface!=prefs.Interface)
        {
            var modes=next.InterfaceThemes==null?new Dictionary<InterfaceKind,string>():new(next.InterfaceThemes);
            modes[next.Interface]=next.Theme;
            next=next with {InterfaceThemes=modes};
        }
        prefs=next;
        ApplySettings();
        Draw();
        RestoreEditorView(snapshot);
        if(panes!=null)panes.RequestedThemeVariant=RequestedThemeVariant;
        if(mapTab?.Window is {} mapWindow)mapWindow.RequestedThemeVariant=RequestedThemeVariant;
        Remember();
    }

    private void Remember()
    {
        if(work==null){Guard(prefs.Write);return;}
        prefs=prefs with { Recent=(prefs.Recent??[]).Prepend(work.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToArray(),Path=work.FilePath, LastPage=page?.Id,Inspector=inspectorOpen,Collapsed=collapsed,SidebarWidth=sidebarWidth };
        Guard(prefs.Write);
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch(Exception ex) { Error(ex.Message); }
    }

    private string FriendlyError(string detail)
    {
        if(detail.Contains("revision conflict",StringComparison.OrdinalIgnoreCase))
            return L("Sayfa başka bir pencerede değişti. Taslağınızı ayrı kaydedin.","Another window changed this page. Save your draft separately.");
        if(detail.Contains("already exists"))return t["exists"];
        if(detail.Contains("encrypted copy could not be written"))
            return L("Şifreli kopya kaydedilemedi. Daha kısa, yazılabilir bir dosya yolu seçin.","Could not save the encrypted copy. Choose a shorter, writable path.");
        if(detail.Contains("Unsupported schema"))return L("Bu çalışma alanı için uyumlu bir Atrament sürümü gerekli.","Use a compatible Atrament version to open this workspace.");
        if(detail.Contains("Not an Atrament workspace"))return L("Bir .atrament çalışma alanı seçin.","Select an Atrament workspace file.");
        if(detail.Contains("Missing page") || detail.Contains("File not found"))
            return L("Sayfa veya dosya bulunamadı. Konumunu kontrol edin.","Page or file missing. Check its location.");
        if(detail.Contains("already open for writing") || detail.Contains("locked",StringComparison.OrdinalIgnoreCase) || detail.Contains("used by another process"))
            return L("Dosya kullanımda. Diğer pencereleri kontrol edip yeniden deneyin.","File in use. Check other windows and retry.");
        if(detail.Contains("denied",StringComparison.OrdinalIgnoreCase))
            return L("Erişim reddedildi. Yazılabilir bir konum seçin.","Access denied. Choose a writable location.");
        if(detail.Contains("disk is full",StringComparison.OrdinalIgnoreCase))
            return L("Yeterli disk alanı yok. Yer açıp tekrar deneyin.","Disk full. Free space and retry.");
        return detail;
    }

    private void Error(string detail)
    {
        message.Text=t["error"]+" · "+FriendlyError(detail);
        ToolTip.SetTip(message,detail);
        banner.IsVisible=true;
    }

    private void Changed(Page next,Guid? field=null,bool record=true)
    {
        if(page?.ReadOnly!=false) return;
        lastTree=null;
        if (record) CurrentHistory.Record(page!,field);
        page=next;
        SetUndoState();
        dirty=true;
        status.Text=t["pending"];
        autosave.Stop();
        autosave.Start();
    }

    private bool Flush()
    {
        autosave.Stop();
        if (!dirty) return true;
        try
        {
            page=work!.Save(page!);
            dirty=false;
            status.Text=t["saved"];
        }
        catch(Exception ex)
        {
            status.Text=HostShortcutLabel(t["failed"]);
            Error(ex.Message);
            return false;
        }
        Guard(RefreshList);
        foreach(var (panel,query) in tables)Guard(()=>RenderResults(panel,query));
        if(displayed==page.Id && fields.Count==page.Blocks.Count)
            for(int i=0;i<fields.Count;i++)
                if(page.Blocks[i].Kind==BlockTypes.Reference)fields[i].Text=LiveText(page.Blocks[i]);
        if (inlineChanged) { Guard(DrawInspector); inlineChanged=false; }
        UpdateTabs();
        Counts();
        return true;
    }

    private void NewPage(Guid? parent=null)
    {
        if (!Flush()) return;
        lastTree=null;
        var fresh=work!.Save(Page.New() with { Parent=parent });
        if (parent.HasValue) folded.Remove(parent.Value);
        view=View.Pages;
        page=fresh;
        Draw();
        titleBox.Focus();
    }

    private void SelectView(View next)
    {
        if (!Flush()) return;
        var first=work!.List(next).FirstOrDefault();
        page=first==null ? null : work.Load(first.Id);
        view=next;
        Draw();
    }

    private async void Pick(string mode,string? selected=null,string? original=null)
    {
        if (!Flush()) return;
        try
        {
            var type=new FilePickerFileType("Atrament") { Patterns=["*.atrament"] };
            var opening=mode=="open";
            if(mode=="importWorkspace")
            {
                original??=(await StorageProvider.OpenFilePickerAsync(new() {Title=t["importWorkspace"],FileTypeFilter=[type]})).FirstOrDefault()?.TryGetLocalPath();
                if(original==null)return;
            }
            var path=selected??(opening
                ? (await StorageProvider.OpenFilePickerAsync(new() { Title=t[mode],FileTypeFilter=[type] })).FirstOrDefault()?.TryGetLocalPath()
                : (await StorageProvider.SaveFilePickerAsync(new()
                {
                    Title=t[mode=="importWorkspace"?"destination08":mode], FileTypeChoices=[type], DefaultExtension="atrament",
                    SuggestedFileName=mode=="backup" ? $"Atrament-{DateTime.Now:yyyyMMdd-HHmmss}.atrament" : null
                }))?.TryGetLocalPath());
            if (path==null || !Flush()) return;
            if (!opening && File.Exists(path)) { Error(t["exists"]); return; }
            if (mode=="backup") { work!.Backup(path); status.Text=t["backed"]; return; }
            Workspace? next;
            if(mode=="importWorkspace")
            {
                next=await ImportWorkspace(original!,path);
                opening=true;
            }
            else
            {
                if (opening && string.Equals(path,work?.FilePath,StringComparison.OrdinalIgnoreCase)) return;
                next=opening ? await OpenWorkspace(path) : Workspace.Create(path,Path.GetFileNameWithoutExtension(path));
            }
            if (next!=null) SwitchWorkspace(next, createFirstPage: !opening);
        }
        catch(Exception ex) { Error(ex.Message); }
    }

    private void SwitchWorkspace(Workspace next, bool createFirstPage = false)
    {
        var old=work;
        var oldPage=page;
        SaveSession();
        if(!ClosePanes()){next.Dispose();return;}
        try
        {
            work=next;
            if (createFirstPage) page=next.Save(Page.New()); else SelectInitial();
        }
        catch
        {
            work=old; page=oldPage;
            next.Dispose();
            throw;
        }
        ResetMap();
        old?.Dispose();
        tabs.Clear(); histories.Clear(); folded.Clear();
        reverseBatch=null; focusMode=false;
        LoadSession();
        asOf=null; view=View.Pages;
        Draw();
        Remember();
    }

    private async void Rename()
    {
        if (!Flush()) return;
        var dialog=new Window { Width=395,Height=174,Title=t["rename"],CanResize=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner, RequestedThemeVariant=RequestedThemeVariant };
        var name=new TextBox { Text=work!.Name };
        var ok=ActionButton(t["save"],()=>dialog.Close(name.Text),primary:true);
        ok.IsDefault=true;
        var actions=Row(ActionButton(t["cancel"],()=>dialog.Close()),ok);
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        dialog.Content=new StackPanel { Margin=new Thickness(22),Spacing=16,Children={name,actions} };
        var result=await dialog.ShowDialog<string?>(this);
        if (!string.IsNullOrWhiteSpace(result)) Guard(()=>{work.Rename(result); Draw();});
    }
}
