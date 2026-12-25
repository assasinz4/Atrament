namespace Atrament;

internal sealed partial class Shell
{
    private void GoHome()
    {
        if(!Flush())return;
        if(!ClosePanes())return;
        SaveSession();Remember();checking?.Cancel();
        work?.Dispose();work=null;ResetViews();reverseBatch=null;lastTree=null;
        HideLinks(); editor.Content=null; titleBox=new(); findInput=null; lastMatch=null;
        displayed=null;watched.Clear();tables.Clear();fields.Clear();grids.Clear();
        generation++;restoreToken++;Draw();
    }

    private static string AppVersion
    {
        get
        {
            var v = typeof(Shell).Assembly.GetName().Version;
            return (v == null ? "Preview" : $"{v.Major}.{v.Minor}.{v.Build} Preview");
        }
    }

    private static bool LooksEncryptedFile(string path)
    {
        try
        {
            Span<byte> header = stackalloc byte[16];
            using var fs = File.OpenRead(path);
            if (fs.Length < 16) return false;
            fs.ReadExactly(header);
            return !header.SequenceEqual("SQLite format 3\0"u8);
        }
        catch { return false; }
    }

    private Control Welcome()
    {
        var logo=Label("Atrament",40,Ink,true);
        var brand=Label($"P R O J E C T    S E R E I N     /     {AppVersion}",11,Accent,true);
        var actions=new StackPanel {Spacing=8,Margin=new Thickness(24),Children={brand,logo}};
        void Add(string key,Action run,string icon,bool primary=false)
        {
            var button=ActionButton(t[key],run,icon,primary:primary);
            button.HorizontalAlignment=HorizontalAlignment.Stretch;button.MinHeight=40;
            actions.Children.Add(button);
        }
        Add("create",()=>WorkspaceDestination(),"plus",true);Add("open",()=>Pick("open"),"workspace");
        Add("importWorkspace",()=>Pick("importWorkspace"),"pages");
        var import=ActionButton(L("İçe aktar","Import"),()=>{},"file");
        import.HorizontalAlignment=HorizontalAlignment.Stretch;import.MinHeight=40;
        Menu(import,(t["importMany"],()=>PickDocuments(false)),(t["importDir"],()=>PickDocuments(true)));
        actions.Children.Add(import);
        var recent=new StackPanel {Spacing=8,Margin=new Thickness(28,24)};
        recent.Children.Add(Label(t["recent"],19,Ink,true));
        var paths=(prefs.Recent??[]).Concat(prefs.Path==null?[]:[prefs.Path]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var drop=Label(t["dropHint"],14,Muted);
        drop.TextWrapping=TextWrapping.Wrap;
        drop.HorizontalAlignment=HorizontalAlignment.Center;
        var zone=new Border {BorderThickness=new Thickness(1),BorderBrush=Rule,CornerRadius=new CornerRadius(8),
            Padding=new Thickness(16,22),Child=drop,Background=Brushes.Transparent};
        recent.Children.Add(zone);
        foreach(var path in paths)
        {
            var exists = File.Exists(path);
            var isEnc = exists && LooksEncryptedFile(path);
            var titleText = (isEnc ? "🔒 " : "") + Path.GetFileNameWithoutExtension(path);
            var parent=Path.GetFileName(Path.GetDirectoryName(path));
            var shortPath=string.IsNullOrEmpty(parent)?path:Path.Combine(parent,Path.GetFileName(path));
            var meta = exists
                ? $"{File.GetLastWriteTime(path):g}  ·  {new FileInfo(path).Length / 1024d:N0} KB  ·  {shortPath}"
                : L("Dosya bulunamadı · ", "Missing file · ") + shortPath;
            var open=ActionButton(Path.GetFileNameWithoutExtension(path),()=>Pick("open",path));
            var hint=Label(meta,12,Muted);hint.TextTrimming=TextTrimming.CharacterEllipsis;
            open.Content=new StackPanel {Spacing=4,Children={Label(titleText,15,exists?Ink:Muted,true),hint}};
            open.HorizontalAlignment=HorizontalAlignment.Stretch;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            ToolTip.SetTip(open,path);
            var forget=ActionButton(t["forget"],()=>SetPrefs(prefs with {Recent=paths.Where(p=>p!=path).ToArray(),
                Path=prefs.Path==path?null:prefs.Path}),"close",true);
            var card=new Border {Background=Side,CornerRadius=new CornerRadius(Design.Radius),Padding=new Thickness(4),
                Child=GridOf("*,Auto","Auto",(open,0,0),(forget,1,0))};
            recent.Children.Add(card);
        }
        var launch=new CheckBox {Content=t["startHome"],IsChecked=prefs.StartHome};
        launch.IsCheckedChanged+=(_,_)=>{prefs=prefs with {StartHome=launch.IsChecked==true};Remember();};
        var theme=Choices(new[]{"system","light","dark"}.Select(k=>t[k]),Array.IndexOf(new[]{"system","light","dark"},prefs.Theme));
        theme.SelectionChanged+=(_,_)=>{if(theme.SelectedIndex>=0)SetPrefs(prefs with {Theme=new[]{"system","light","dark"}[theme.SelectedIndex]});};
        var gallery=ActionButton(InterfaceGalleryName,()=>OpenInterfaceGallery(),"appearance");
        gallery.Name="OpenInterfaceGallery";
        var appearance=new ContentControl {Name="AppearanceHost",
            Content=new WrapPanel {Children={gallery,theme,Settings(),ActionButton(t["updates"],UpdateDialog)}}};
        var actionPane=new Border {Child=actions,Background=Side,CornerRadius=new CornerRadius(Design.Kind==InterfaceKind.Classic?12:Design.Radius)};
        var recentPane=new ScrollViewer {Content=recent,MaxHeight=404};
        Grid surface;
        switch(Design.Kind)
        {
            case InterfaceKind.Mac:
                surface=GridOf("*,302","Auto,Auto",(recentPane,0,0),(actionPane,1,0),(appearance,0,1),(launch,1,1));
                surface.MaxWidth=830;
                break;
            case InterfaceKind.Gnome:
                var compact=GridOf("285,*","Auto",(actionPane,0,0),(recentPane,1,0));
                surface=GridOf("*","Auto,Auto,Auto",(appearance,0,0),(compact,0,1),(launch,0,2));
                surface.MaxWidth=870;
                break;
            default:
                surface=GridOf("320,*","Auto,Auto",(actionPane,0,0),(recentPane,1,0),(launch,0,1),(appearance,1,1));
                surface.MaxWidth=960;
                break;
        }
        surface.Margin=new Thickness(30);surface.RowSpacing=15;
        surface.VerticalAlignment=VerticalAlignment.Center;
        return new ScrollViewer {Content=surface,VerticalContentAlignment=VerticalAlignment.Center};
    }
}
