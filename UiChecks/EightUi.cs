using System.Text;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Media.Imaging;
using Atrament.Core;
using Page=Atrament.Core.Page;

namespace Atrament.UiChecks;

internal static class EightUi
{
    private static void Assert(bool ok,string message)
    {
        if(!ok)throw new Exception(message);
        Console.WriteLine("PASS "+message);
    }
    private static async Task CheckHomeImport(IClassicDesktopStyleApplicationLifetime life)
    {
        var root=Preferences.Folder;
        var source=Directory.CreateDirectory(Path.Combine(root,"Öyküler")).FullName;
        var sub=Directory.CreateDirectory(Path.Combine(source,"Alt klasör")).FullName;
        File.WriteAllText(Path.Combine(source,"Bir.txt"),"Özgün");
        File.WriteAllText(Path.Combine(sub,"İki.md"),"# İki");
        var destination=Path.Combine(root,"Kopyam.atrament");
        var existing=Path.Combine(root,"Var.atrament");
        File.WriteAllText(existing,"untouched");
        async Task Wait(Func<bool> ready)
        {
            for(int i=0;i<150 && !ready();i++)await Task.Delay(40);
            if(!ready())throw new Exception("Timed out waiting for folder import");
        }
        async Task<(Shell Main,Window Dialog,TextBox Path,Button Save,TextBlock Feedback)> Begin(string folder)
        {
            new Preferences(StartHome:true,Spelling:"off").Write();
            var main=new Shell(null);main.Show();await Task.Delay(300);
            var transfer=new DataTransfer();
            transfer.Add(DataTransferItem.CreateFile(await main.StorageProvider.TryGetFolderFromPathAsync(new Uri(folder))));
            main.RaiseEvent(new DragEventArgs(DragDrop.DropEvent,transfer,main,new Point(10,10),KeyModifiers.None));
            await Wait(()=>life.Windows.Any(w=>w!=main && w.IsVisible));
            var dialog=life.Windows.Single(w=>w!=main);
            await Task.Delay(150);
            var controls=dialog.GetVisualDescendants().ToArray();
            return (main,dialog,controls.OfType<TextBox>().Single(x=>x.Name=="ImportDestination"),
                controls.OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="Kaydet ve içe aktar"),
                controls.OfType<TextBlock>().Single(x=>x.Name=="ImportFeedback"));
        }
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var test=await Begin(source);
        Assert(test.Path.Text==Path.Combine(root,"Öyküler.atrament"),"home folder save suggests a usable workspace name");
        test.Path.Text=existing;Click(test.Save);
        Assert(test.Save.IsEnabled && test.Feedback.Text!.Contains("zaten var") && File.ReadAllText(existing)=="untouched",
            "conflicting destination shows retryable error without overwrite");
        test.Path.Text=Path.Combine(root,"Kopyam");
        Click(test.Save);
        await Wait(()=>!test.Dialog.IsVisible || test.Save.IsEnabled);
        Assert(!test.Dialog.IsVisible && Preferences.Read().Path==destination && File.Exists(destination),
            "save from home creates and opens the workspace with extension");
        test.Main.Close();
        using(var db=Workspace.Open(destination))
        {
            var docs=db.List();
            var folder=docs.Single(x=>x.Title=="Öyküler");
            var child=docs.Single(x=>x.Title=="Alt klasör");
            var one=db.Load(docs.Single(x=>x.Title=="Bir").Id);
            Assert(child.Parent==folder.Id && docs.Single(x=>x.Title=="İki").Parent==child.Id &&
                one.Parent==folder.Id && one.Blocks.Single().Kind==BlockTypes.Paragraph &&
                one.Blocks[0].Text=="Özgün" && File.ReadAllText(Path.Combine(source,"Bir.txt"))=="Özgün",
                "nested folder saves independent editable blocks and leaves source alone");
        }
        var unsupported=Directory.CreateDirectory(Path.Combine(root,"Unsupported")).FullName;
        File.WriteAllText(Path.Combine(unsupported,"raw.bin"),"raw");
        var retry=await Begin(unsupported);
        var output=retry.Path.Text!;
        Click(retry.Save);await Wait(()=>retry.Save.IsEnabled);
        Assert(retry.Feedback.Text!.Contains("aktarılamadı") && !File.Exists(output),
            "no empty workspace on total conversion failure");
        retry.Dialog.GetVisualDescendants().OfType<ComboBox>().Single().SelectedIndex=1;
        Click(retry.Save);await Wait(()=>!retry.Dialog.IsVisible || retry.Save.IsEnabled);
        Assert(!retry.Dialog.IsVisible && File.Exists(output),"retry in attachment mode succeeds");
        retry.Main.Close();
    }

    private static async Task CheckUpdates()
    {
        var root=Directory.CreateDirectory(Path.Combine(Preferences.Folder,"publisher")).FullName;
        var file=Path.Combine(root,"update.zip");
        using(var zip=ZipFile.Open(file,ZipArchiveMode.Create))
            foreach(var name in new[]{"Atrament.exe","Atrament.dll","Core.dll","Atrament.runtimeconfig.json","Atrament.deps.json","Dictionaries/tr/index.dic"})
            {
                using var data=zip.CreateEntry(name).Open();
                data.Write(Encoding.UTF8.GetBytes("fixture"));
            }
        var release=new Release("0.9.9","Stable","update.zip",Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))),"Notes");
        var raw=JsonSerializer.SerializeToUtf8Bytes(new[]{release,release with {Version="0.7.0"},release with {Channel="Preview",Version="1.0.0"}});
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var settings=new UpdateSettings(root,key.ExportSubjectPublicKeyInfoPem(),"Stable",true);
        var manifest=Path.Combine(root,"catalog.json");
        File.WriteAllBytes(manifest,raw);
        File.WriteAllBytes(Path.Combine(root,"catalog.sig"),key.SignData(raw,HashAlgorithmName.SHA256));
        var catalog=await UpdateSource.Check(settings);
        Assert(UpdateSource.Available(catalog,settings).Single()==release &&
            UpdateSource.Available(catalog,settings with {Channel="Preview"}).Single().Version=="1.0.0","signed channel selection and downgrade exclusion");
        File.AppendAllText(manifest," ");
        bool invalid=false;
        try{await UpdateSource.Check(settings);}catch(CryptographicException){invalid=true;}
        Assert(invalid,"tampered release metadata rejected");
        var prefs=File.ReadAllBytes(Path.Combine(Preferences.Folder,"preferences.json"));
        await UpdateSource.Install(settings,catalog,release);
        string executable=UpdateSource.InstalledExecutable(settings)!;
        Assert(File.Exists(executable) && prefs.SequenceEqual(File.ReadAllBytes(Path.Combine(Preferences.Folder,"preferences.json"))),
            "verified side-by-side staging leaves preferences intact");
        File.AppendAllText(file,"!");
        bool broken=false;
        try{await UpdateSource.Install(settings,catalog,release);}catch(CryptographicException){broken=true;}
        Assert(broken && UpdateSource.InstalledExecutable(settings)==executable,"damaged download cannot replace verified release");
        File.AppendAllText(executable,"x");
        bool changed=false;
        try{UpdateSource.InstalledExecutable(settings);}catch(InvalidDataException){changed=true;}
        Assert(changed,"installation checked again before launch");
    }

    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        var path=Path.Combine(Preferences.Folder,"Desk.atrament");
        Guid id;
        using(var db=Workspace.Create(path,"Desk"))
        {
            db.Save(Page.New() with {Title="Books",Folder=true});
            db.Save(Page.New() with {Title="Notes"});
            id=db.Save(Page.New() with {Title="Letter"}).Id;
        }
        new Preferences(Path:path,LastPage:id,Recent:[path],Spelling:"off").Write();
        var window=new Shell(null);window.Show();await Task.Delay(500);
        IEnumerable<T> Find<T>(Window w)=>w.GetVisualDescendants().OfType<T>();
        Button ButtonOf(Window w,string name)=>Find<Button>(w).First(x=>AutomationProperties.GetName(x)==name);
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(ButtonOf(window,"Desk").IsVisible && Find<ContentControl>(window).Any(x=>x.Name=="AppearanceHost"),"workspace home, appearance and recents");
        if(life.Args is ["--preview"])
        {
            var control=(Control)window.Content!;
            using var screenshot=new RenderTargetBitmap(new PixelSize((int)control.Bounds.Width,(int)control.Bounds.Height));
            screenshot.Render(control);screenshot.Save(".local/home.png");
        }
        Click(ButtonOf(window,"Güncellemeler"));await Task.Delay(250);
        var updates=life.Windows.Single(w=>w!=window);
        Assert(Find<ComboBox>(updates).Any(x=>x.Items.Contains("Stable") && x.Items.Contains("Preview")),"update settings in startup screen");
        updates.Close();await Task.Delay(100);
        Find<CheckBox>(window).First(x=>x.Content as string=="Başlangıç ekranıyla aç").IsChecked=false;
        Click(ButtonOf(window,"Desk"));await Task.Delay(300);
        Button Tree(string title)=>Find<Button>(window).First(x=>AutomationProperties.GetName(x)==title &&
            x.ContextMenu?.Items.OfType<MenuItem>().Any(m=>Equals(m.Header,"Yukarı taşı"))==true);
        var from=Tree("Letter");var to=Tree("Books");
        using(var pointer=new Pointer(65,PointerType.Mouse,true))
        {
            var p=from.TranslatePoint(new Point(8,16),window)!.Value;
            var q=to.TranslatePoint(new Point(8,16),window)!.Value;
            from.RaiseEvent(new PointerPressedEventArgs(from,pointer,window,p,1,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),0,1));
            from.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,from,pointer,window,q,2,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.Other),0));
            from.RaiseEvent(new PointerReleasedEventArgs(from,pointer,window,q,3,
                new PointerPointProperties(0,PointerUpdateKind.LeftButtonReleased),0,MouseButton.Left));
        }
        await Task.Delay(300);
        double Left(string title)=>Tree(title).TranslatePoint(default,window)!.Value.X;
        Assert(Left("Letter")>Left("Books"),"pointer drag nests page inside folder");
        window.RaiseEvent(new KeyEventArgs {RoutedEvent=InputElement.KeyDownEvent,Key=Key.Z,KeyModifiers=KeyModifiers.Control});
        await Task.Delay(250);
        Assert(Left("Letter")==Left("Books"),"Ctrl+Z restores tree placement");
        Click(ButtonOf(window,"Özellik ekle"));await Task.Delay(200);
        var form=life.Windows.Single(x=>x!=window);
        Find<TextBox>(form).Single(x=>x.Name=="FactName").Text="Sources";
        Find<ComboBox>(form).First(x=>x.Items.Contains("Sayfa başvuruları")).SelectedItem="Sayfa başvuruları";
        await Task.Delay(180);
        foreach(var checkbox in Find<CheckBox>(form).Where(x=>x.Content is "Books" or "Notes"))checkbox.IsChecked=true;
        Click(ButtonOf(form,"Kaydet"));await Task.Delay(240);
        Assert(!form.IsVisible && Find<TextBlock>(window).Any(x=>x.Text=="Books · Notes"),"multi-page property selection");
        var embed=((MenuFlyout)ButtonOf(window,"Sayfa sırası").Flyout!).Items.OfType<MenuItem>()
            .First(x=>Equals(x.Header,"Sonuçları sayfaya ekle"));
        embed.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));await Task.Delay(300);
        Assert(Find<TextBox>(window).Any(x=>x.IsReadOnly && x.Text=="Canlı tablo"),"embedded result table in ordinary editor");
        var dir=Directory.CreateDirectory(Path.Combine(Preferences.Folder,"documents")).FullName;
        var txt=Path.Combine(dir,"note.txt");
        File.WriteAllText(txt,"Original");
        File.WriteAllText(Path.Combine(dir,"other.csv"),"3,4");
        var transfer=new DataTransfer();
        transfer.Add(DataTransferItem.CreateFile(await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(dir))));
        var drop=new DragEventArgs(DragDrop.DropEvent,transfer,window,new Point(10,10),KeyModifiers.None);
        window.RaiseEvent(drop);
        Assert(drop.Handled && drop.DragEffects==DragDropEffects.Copy,"folder drop routed as a copy");
        await Task.Delay(400);
        var import=life.Windows.Single(w=>w!=window);
        Click(ButtonOf(import,"İçe aktar"));
        for(int i=0;i<80 && Find<Button>(import).Any(b=>b.IsVisible && !b.IsEnabled && AutomationProperties.GetName(b)=="İçe aktar");i++)await Task.Delay(50);
        await Task.Delay(250);import.Close();
        Assert(File.ReadAllText(txt)=="Original" && Left("note")>Left("documents"),"folder import and unchanged source");
        File.Delete(txt);
        window.Close();window=new Shell(null);window.Show();await Task.Delay(400);
        Assert(Tree("note").IsVisible,"automatic workspace reopen");
        window.Close();
        using(var db=Workspace.Open(path))
            Assert(db.Load(db.List().Single(x=>x.Title=="note").Id).Blocks.Single().Text=="Original" &&
                db.Load(id).Parent==null && db.Load(id).Blocks.Last().Kind==BlockTypes.Query &&
                db.Load(id).Info.Facts.Single().Binding?.Pages?.Length==2 && !db.Index().Edges().Any(),"native content, embedded view and page properties persist without semantic edges");
        await CheckHomeImport(life);
        await CheckUpdates();
    }
}
