using Avalonia.Controls.Primitives;

namespace Atrament;

internal sealed partial class Shell
{
    private void Draw()
    {
        if (work!=null) setup=work.Settings;
        FontFamily=InterfaceFont;
        ConfigureNativeMenu();
        Title=work is null ? "Atrament" : work.Name+"  ·  Atrament";
        Background=Paper;
        Foreground=Ink;
        message=Label("",13,Ink);
        message.TextWrapping=TextWrapping.Wrap;
        banner=new Border
        {
            Background=Tint,Padding=new Thickness(14,5),IsVisible=false,
            Child=GridOf("*,Auto","Auto",(message,0,0),(ActionButton(t["close"],()=>banner.IsVisible=false,"close",true),1,0))
        };
        status=Label(dirty ? t["pending"] : t["saved"],12,Muted);
        stats=Label("",12,Muted);
        bool footerStatus=work!=null && Design.Kind is InterfaceKind.Mac or InterfaceKind.Gnome && !focusMode;
        var footer=new Border
        {
            BorderBrush=Rule,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(18,0),
            Child=GridOf("Auto,*,Auto","*", (Label("●   "+t["local"],12,Muted),0,0),(footerStatus?status:new Border(),1,0),(stats,2,0))
        };
        if(footerStatus){status.HorizontalAlignment=HorizontalAlignment.Left;status.Margin=new Thickness(12,0,0,0);}
        if (work!=null) ToolTip.SetTip(footer,work.FilePath);
        var body=work==null ? Welcome() : MainPanel();
        var root=GridOf("*","Auto,*,32",(banner,0,0),(body,0,1),(footer,0,2));
        root.Background=Paper;
        Content=root;
        drawnTheme=ActualThemeVariant;
    }

    private Button Settings()
    {
        var settings=ActionButton(t["settings"],()=>{},"settings");
        var items=new List<(string, Action)>();
        if (work!=null) items.Add((t["profile"],ProfileDialog));
        items.Add((L("Klavye kısayolları","Keyboard shortcuts"),ShortcutDialog));
        items.Add((t["updates"],UpdateDialog));
        items.Add(((prefs.StartHome?"✓  ":"")+t["startHome"],()=>SetPrefs(prefs with {StartHome=!prefs.StartHome})));
        items.Add((t["spelling"],SpellOptions));
        items.Add(((prefs.SelectionTools?"✓  ":"")+L("Seçimde biçimlendirme çubuğu","Formatting toolbar on selection"),
            ()=>SetPrefs(prefs with {SelectionTools=!prefs.SelectionTools})));
        items.Add((InterfaceGalleryName,()=>OpenInterfaceGallery()));
        foreach (var theme in new[]{"dark","light","system"})
            items.Add(((prefs.Theme==theme ? "✓  " : "")+t[theme],()=>SetPrefs(prefs with {Theme=theme})));
        items.Add(("Türkçe",()=>SetPrefs(prefs with {Language="tr"})));
        items.Add(("English",()=>SetPrefs(prefs with {Language="en"})));
        Menu(settings,items.ToArray());
        return settings;
    }

    private double sidebarWidth=262;
    private Button currentViewButton=new(),inspectorButton=new();
    private ContentControl studioHost=new();
    private Action? arrangeSidebar;

    private (string,Action)[] WorkspaceCommands()
    {
        var commands=new List<(string,Action)> { (t["home08"],GoHome),(L("Komut paleti · ","Command palette · ")+KeyFor("palette"),OpenCommandPalette),(t["importMany"],()=>PickDocuments(false)),(t["importDir"],()=>PickDocuments(true)),(t["template"],FromTemplate), (t["open"],()=>Pick("open")),(t["create"],()=>WorkspaceDestination()),
            (t["rename"],Rename),(t["backup"],()=>Pick("backup")),(BackupNowLabel,RollingBackupNow),(BackupListLabel,BackupList),(L("Parola değiştir / şifresiz kopya","Change password / decrypted copy"),ChangePasswordDialog),(t["profile"],ProfileDialog),
            (t["worlds"],ChooseWorld),(L("Tüm dünyalarda ara","Search across all worlds"),CrossWorldSearchDialog),(t["layouts"],LayoutDialog),(BatchCommandName(),BatchDialog),
            (L("Markdown klasörü dışa aktar","Export Markdown vault"),()=>ExportMarkdownVaultDialog(false)),
            (L("Kaynak paketi (.md) oluştur","Export context bundle (.md)"),()=>ExportMarkdownVaultDialog(true)),
            (t["json"],ExportJson),(L("JSON'dan çalışma alanı içe aktar","Import workspace from JSON"),ImportJsonWorkspaceDialog),
            (L("Serein yama paketi uygula","Apply Serein patch (.json)"),ApplySereinPatchDialog),
            (L("Çalışma alanını sıkıştır","Compact unused assets"),CompactWorkspaceAssets),
            (L("Çöp kutusunu boşalt","Empty trash"),EmptyTrashDialog) };
        commands.Insert(4,(EncryptCopyName,()=>CreateEncryptedWorkspace(true)));
        commands.Add((InterfaceGalleryName,()=>OpenInterfaceGallery()));
        if(work?.IsEncrypted==true)commands.Insert(5,(LockWorkspaceName,GoHome));
        if(lastTree!=null)commands.Insert(0,(t["undoTree"],()=>Guard(UndoTree)));
        if (reverseBatch!=null) commands.Add((t["batchUndo"],()=>Guard(BatchUndo)));
        return commands.ToArray();
    }

    private Control MainPanel()
    {
        arrangeSidebar=null;
        compactWorkspace=false;
        studioHost=new ContentControl();
        editor=new ContentControl { HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch };
        var toggle=ActionButton(t["toggle"],ToggleSidebar,"toggle",true);
        var workspace=ActionButton(work!.Name+"   ⌄",()=>{},"workspace");
        workspace.MaxWidth=310;
        Menu(workspace,WorkspaceCommands());
        var details=inspectorButton=ActionButton(t["inspector"],ToggleInspector,"inspector",true);
        if (inspectorOpen) details.Background=Tint;
        var identity=Label(work.Space=="main" ? t[setup.Profile.ToString()] : work.Worlds().Single(w=>w.Id==work.Space).Name,12,Muted);
        identity.Margin=new Thickness(8,0);
        var atlas=ActionButton(t["Atlas"],AtlasMenuAction,"entities");
        atlas.IsVisible=Enabled(Modules.Atlas);
        inspector=new ContentControl {HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        if(focusMode && page!=null) { ShowEditor();return editor; }
        inspector.Width=Design.Kind==InterfaceKind.Plasma?256:282;
        var body=GridOf("*,Auto","*",(editor,0,0),(inspector,1,0));
        inspector.Name="PageInspector";
        inspector.HorizontalAlignment=HorizontalAlignment.Right;
        editor.AddHandler(PointerPressedEvent,(_,_)=>{
            if(inspectorOverlay){inspectorOverlay=false;arrangeSidebar?.Invoke();}
        },Avalonia.Interactivity.RoutingStrategies.Tunnel,true);
        var nav=Sidebar();
        var tabsSurface=TabStrip();
        var (windowBar,center)=ComposeWorkspace(toggle,workspace,identity,atlas,details,tabsSurface,body);
        ShowEditor();
        var divider=new GridSplitter { Width=3,Background=Rule,ResizeDirection=GridResizeDirection.Columns };
        var layout=GridOf("262,3,*","*",(nav,0,0),(divider,1,0),(center,2,0));
        var column=layout.ColumnDefinitions[0];
        column.MaxWidth=360;
        column.MinWidth=collapsed?0:216;
        column.Width=new GridLength(collapsed?0:sidebarWidth);
        layout.ColumnDefinitions[1].Width=new GridLength(collapsed?0:3);
        nav.IsVisible=divider.IsVisible=!collapsed;
        divider.DragCompleted += (_,_)=>{sidebarWidth=column.ActualWidth;Remember();};
        arrangeSidebar=()=>{
            double width=body.Bounds.Width>0?body.Bounds.Width:Bounds.Width-(collapsed?0:sidebarWidth+3);
            compactWorkspace=width<inspector.Width+500;
            if(!compactWorkspace || page==null)inspectorOverlay=false;
            Grid.SetColumn(inspector,compactWorkspace?0:1);
            inspector.IsVisible=page!=null && (compactWorkspace?inspectorOverlay:inspectorOpen);
            details.Background=inspector.IsVisible?Tint:Brushes.Transparent;
        };
        body.SizeChanged+=(_,_)=>arrangeSidebar?.Invoke();
        arrangeSidebar();
        return PlaceWindowBar(windowBar,layout);
    }

    private Control Sidebar()
    {
        var mark=new Avalonia.Controls.Shapes.Path
        {
            Data=Geometry.Parse("M1 27 L6 8 L19 1 L27 9 L20 22 L1 27 L12 16 A3 3 0 1 0 11 15 Z M15 4 L24 13"),
            Fill=Accent,Width=29,Height=30
        };
        var brand=Row(mark,Label(" Atrament",21,Ink,true));
        brand.Margin=new Thickness(6,2,0,14);
        var create=ActionButton(t["new"],()=>NewPage(),"plus",primary:true);
        create.HorizontalAlignment=HorizontalAlignment.Stretch;
        create.HorizontalContentAlignment=HorizontalAlignment.Center;
        ToolTip.SetTip(create,KeyFor("new"));
        search=new TextBox { PlaceholderText=t["search"],PlaceholderForeground=Muted,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,4,0,10) };
        ToolTip.SetTip(search,KeyFor("search")+" · title:  path:  tag:  type:  text:  has:  canon:  property:  -tag:");
        search.TextChanged += (sender,_)=>{if (sender==search) Guard(RefreshList);};
        var top=new StackPanel { Spacing=4 };
        var destinations=new StackPanel {Spacing=3};
        currentViewButton=new Button();
        foreach (var option in Enum.GetValues<View>())
        {
            if (!VisibleView(option)) continue;
            var key=option.ToString().ToLowerInvariant();
            var button=ActionButton(t[key],()=>SelectView(option),key,Design.Kind==InterfaceKind.Windows);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            if (option==view)currentViewButton=button;
            destinations.Children.Add(button);
        }
        mapButton=ActionButton(LinkMapName,()=>LinkMap(),"network",Design.Kind==InterfaceKind.Windows);
        mapButton.Name="OpenLinkMap";
        mapButton.HorizontalAlignment=HorizontalAlignment.Stretch;
        ToolTip.SetTip(mapButton,LinkMapName+" · "+KeyFor("linkMap"));
        destinations.Children.Add(mapButton);
        var caption=Label(t[view.ToString().ToLowerInvariant()].ToUpper(),11,Muted,true);
        caption.LetterSpacing=1.3;
        caption.Margin=new Thickness(10,21,0,5);
        var sort=ActionButton(t["sort07"],()=>{},"expanded",true);
        Menu(sort,(t["newFolder"],()=>NewFolder()),(t["embed"],()=>Embed(new(view,search.Text??""))),(t["alphabetic"],()=>{sortMode=0;RefreshList();}),
            (t["modifiedFirst"],()=>{sortMode=1;RefreshList();}),(t["manualSort"],()=>{sortMode=2;RefreshList();}));
        var treeHeader=GridOf("*,Auto","Auto",(caption,0,0),(sort,1,0));
        var dock=BuildSidebarTop(top,destinations,brand,create,treeHeader,sort);
        links=new StackPanel { Spacing=2 };
        RefreshList();
        var list=new ScrollViewer { Content=links, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        referenceArea=new ScrollViewer {Name="SidebarLinks",IsVisible=false,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var bottom=GridOf("*,Auto","Auto",(Settings(),0,0),(Label(AppVersion,11,Muted),1,0));
        var contents=GridOf("*","Auto,*,Auto,Auto",(top,0,0),(list,0,1),(referenceArea,0,2),(bottom,0,3));
        var sidebar=new Border {Name="LeftSidebar",Background=Side,Padding=SidebarPadding(),
            Child=dock==null?contents:GridOf("Auto,*","*",(dock,0,0),(contents,1,0)) };
        referenceArea.MaxHeight=180;
        sidebar.SizeChanged+=(_,e)=>referenceArea.MaxHeight=Math.Clamp((e.NewSize.Height-top.Bounds.Height-76)*.5,56,340);
        return sidebar;
    }

    private void RefreshList()
    {
        links.Children.Clear();treeTargets.Clear();
        var results=Sorted(work!.List(view,search.Text??""));
        if (results.Count==0) links.Children.Add(Label("  "+t["none"],13,Muted));
        else if (view==View.Trash)
        {
            var empty=ActionButton(L("Çöp kutusunu boşalt","Empty trash"),EmptyTrashDialog,"trash");
            empty.HorizontalAlignment=HorizontalAlignment.Stretch;
            links.Children.Add(empty);
        }
        var tree=view==View.Pages && string.IsNullOrWhiteSpace(search.Text);
        var parents=results.Select(x=>x.Parent).ToHashSet();
        var rows=tree ? Hierarchy.Tree(results,folded) : results.Select(x=>(x,0));
        foreach (var (item,depth) in rows)
        {
            var name=string.IsNullOrWhiteSpace(item.Title) ? t["title"] : item.Title;
            var button=ActionButton(name,()=>
            {
                if (!Flush()) return;
                var term=SearchTerms.Needle(search.Text??"");
                page=work.Load(item.Id);
                RefreshList(); ShowEditor();
                if(term.Length>0)FindOpen(term);
            });
            if(view!=View.Trash) button.ContextMenu=PageMenu(item.Id,false);
            if(tree)AttachTreeDrag(button,item);
            button.Content=Label((item.Folder?"▰   ":"")+(item.Locked?"◇  ":"")+(item.Starred ? "★   " : "")+name,14,item.Id==page?.Id ? Accent : Ink);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if (item.Id==page?.Id) button.Background=Tint;
            ToolTip.SetTip(button,new TextBlock{Text=name,TextWrapping=TextWrapping.Wrap,MaxWidth=460});
            if (!tree) { links.Children.Add(button); continue; }
            Control arrow=new Border { Width=26 };
            if (parents.Contains(item.Id))
            {
                var hidden=folded.Contains(item.Id);
                var toggle=ActionButton(t[hidden ? "expand" : "fold"],()=>
                {
                    if (!folded.Add(item.Id)) folded.Remove(item.Id);
                    RefreshList();
                },hidden ? "folded" : "expanded",true);
                toggle.Padding=new Thickness(2);
                arrow=toggle;
            }
            var row=GridOf("26,*","Auto",(arrow,0,0),(button,1,0));
            row.Margin=new Thickness(Math.Min(6,depth)*(Design.Kind==InterfaceKind.Windows?10:15),0,0,0);
            links.Children.Add(row);
        }
    }
}
