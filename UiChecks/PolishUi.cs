using System.Reflection;
using Atrament.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Page=Atrament.Core.Page;

namespace Atrament.UiChecks;
internal static class PolishUi
{
    private static T[] Find<T>(Visual root)=>root.GetVisualDescendants().OfType<T>().ToArray();
    private static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static Button Btn(Visual w,string title)=>Find<Button>(w).First(b=>AutomationProperties.GetName(b)==title);
    private static void Check(bool value,string test)
    {
        if(!value)throw new Exception(test);
        Console.WriteLine("PASS 0.9.8 "+test);
    }
    private static async Task Snap(Window w,string name)
    {
        await Task.Delay(260);w.UpdateLayout();
        var root=Environment.GetEnvironmentVariable("ATRAMENT_INTERFACE_PREVIEWS");
        if(root==null)return;
        Directory.CreateDirectory(root);
        var view=(Control)w.Content!;
        using var b=new RenderTargetBitmap(new PixelSize((int)view.Bounds.Width,(int)view.Bounds.Height));
        b.Render(view);b.Save(Path.Combine(root,name+".png"));
    }
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        string path=Path.Combine(Preferences.Folder,"Ada.atrament");
        Guid chapter;
        const string title="Kuzey Feneri ve Kayıp Haritanın İzinde";
        using(var w=Workspace.Create(path,"Ada"))
        {
            chapter=w.Save(Page.New() with {Title=title,Blocks=[
                Block.New(BlockTypes.Heading).Edit("Akşam nöbeti"),
                Block.New().Edit("Limanın en uzak iskelesine kadar yürüdü. Defterde yazılı üç ismin üzeri çizilmişti."),
                Block.New(BlockTypes.Sheet) with {Text="10\t=A2\n20\t=IF(A1=10,5,1/0)\n30\t=SUM(A1:A3)",CellStyles=[new(2,0,StyleFlags.Bold)]},
                Block.New().Edit("Dalgalar kayalara vuruyordu."),
                new EmbeddedViewSpec("kanban","Yolculuk","Bekliyor,Denizde","Ada").AsBlock(),
                Block.New().Edit("Kıyıyı gördüklerinde saat çok geçti.")]}).Id;
            foreach(var name in new[]{"Ada tarihi","Gemiler","Harita","Ada halkı","Yolculuk","Kaptan"})
                w.Save(Page.New() with{Title=name});
        }
        new Preferences(Path:path,Recent:[path],LastPage:chapter,Spelling:"off",Shortcuts:new(){["find"]="Ctrl+Alt+F"},
            Interface:InterfaceKind.Windows,Theme:"light",SelectionTools:true).Write();
        var sh=new Shell(path);sh.Show();
        Window Child()=>life.Windows.Single(w=>w!=sh);
        void Call(string method,params object?[] args)=>typeof(Shell).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(sh,args);
        var data=()=> (Workspace)typeof(Shell).GetField("work",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(sh)!;
        TextBox Cell(string addr)=>Find<TextBox>(sh).Single(x=>AutomationProperties.GetName(x)==addr);
        await Task.Delay(550);
        await Snap(sh,"document");
        Check(!Find<TextBlock>(sh).Any(t=>t.Text=="BELGE ANAHATTI"),"details has no duplicate outline");
        Click(Btn(sh,"Anahat"));await Task.Delay(160);
        Check(Find<TextBlock>(sh).Any(t=>t.Text=="BELGE ANAHATTI"),"outline tab");
        Click(Btn(sh,"Özellikler"));
        sh.Width=900;sh.Height=620;await Snap(sh,"narrow");
        ContentControl Panel()=>Find<ContentControl>(sh).Single(x=>x.Name=="PageInspector");
        Check(!Panel().IsVisible && Find<Border>(sh).Single(x=>x.Name=="DocumentToolbar").Bounds.Height<52,"narrow one-line toolbar");
        Click(Btn(sh,"Sayfa bilgileri"));await Snap(sh,"overlay");
        Check(Panel().IsVisible && Find<Border>(sh).Single(x=>x.Name=="LeftSidebar").IsVisible,"inspector overlays with navigation available");
        Click(Btn(sh,"Sayfa bilgileri"));Click(Btn(sh,"Kenar çubuğu"));await Task.Delay(180);
        Check(!Find<Border>(sh).Single(x=>x.Name=="LeftSidebar").IsVisible,"left button toggles left sidebar");
        Click(Btn(sh,"Kenar çubuğu"));sh.Width=1150;sh.Height=760;await Task.Delay(260);
        Check(Panel().IsVisible,"wide panel restored");
        var box=Find<TextBox>(sh).First(x=>x.Text?.StartsWith("Limanın")==true);
        box.Focus();box.SelectionStart=0;box.SelectionEnd=7;
        Call("ShowSelectionTools",box,new Point(130,250));await Snap(sh,"selection");
        var popup=Find<Border>(sh).Single(b=>b.Name=="SelectionTools");
        Click(Find<Button>(popup)[0]);Call("Flush");
        Check(data().Load(chapter).Blocks[1].Spans.Any(s=>s.Style.HasFlag(StyleFlags.Bold)),"floating toolbar formats selection");
        Cell("A2").Focus();await Snap(sh,"cell");
        Check(Cell("B2").Text=="5" && Btn(sh,"Satır").IsVisible,"sheet focus and IF");
        Cell("A2").ContextMenu!.Items.OfType<MenuItem>().First(x=>Equals(x.Header,"Satırı sil")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(200);Cell("A1").Focus();await Task.Delay(170);
        Check(Cell("B1").Text=="#REF!" && Cell("A2").FontWeight==Avalonia.Media.FontWeight.Bold,"sheet references and formats move together");
        Cell("B1").Focus();await Snap(sh,"formula-error");
        Check(Find<TextBlock>(sh).Any(x=>x.Text?.Contains("silinmiş")==true),"formula error explanation");
        Click(Btn(sh,"Geri al · Ctrl+Z"));await Task.Delay(200);
        Check(Cell("A3").FontWeight==Avalonia.Media.FontWeight.Bold && Cell("B1").Text=="20","undo row delete");
        Call("OpenCommandPalette");await Task.Delay(280);
        var palette=Child();var input=Find<TextBox>(palette).First();
        await Snap(palette,"commands");
        input.Text="Sayfada bul";await Task.Delay(200);
        Check(Find<TextBlock>(palette).Any(x=>x.Text=="Ctrl+Alt+F"),"actual custom shortcut in palette");
        input.Text="no-match-xyz";await Task.Delay(160);
        Check(Find<TextBlock>(palette).Any(x=>x.Text=="Eşleşme yok"),"explicit no results");
        Click(Btn(palette,"Aramayı temizle"));await Task.Delay(140);
        input.Text="Gemiler";await Task.Delay(180);
        input.RaiseEvent(new KeyEventArgs { RoutedEvent=InputElement.KeyDownEvent,Key=Key.Enter });
        await Task.Delay(240);
        Border Tabs()=>Find<Border>(sh).Single(x=>x.Name=="DocumentTabs");
        var from=Btn(Tabs(),"Gemiler");var to=Btn(Tabs(),title);
        using(var pointer=new Avalonia.Input.Pointer(43,PointerType.Mouse,true))
        {
            var p=from.TranslatePoint(new Point(12,14),sh)!.Value;
            var q=to.TranslatePoint(new Point(5,14),sh)!.Value;
            from.RaiseEvent(new PointerPressedEventArgs(from,pointer,sh,p,1,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),0,1));
            from.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,from,pointer,sh,q,2,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.Other),0));
            from.RaiseEvent(new PointerReleasedEventArgs(from,pointer,sh,q,3,
                new PointerPointProperties(0,PointerUpdateKind.LeftButtonReleased),0,MouseButton.Left));
        }
        await Task.Delay(180);
        Check(Find<Button>(Tabs()).First(b=>AutomationProperties.GetName(b) is title or "Gemiler")==Btn(Tabs(),"Gemiler"),"pointer reorders tabs");
        var open=Btn(Tabs(),"Gemiler");
        open.ContextMenu!.Items.OfType<MenuItem>().First(x=>Equals(x.Header,"Sekmeyi sabitle")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Delay(170);
        Check(Find<Button>(Tabs()).First(b=>AutomationProperties.GetName(b) is title or "Gemiler")==Btn(Tabs(),"Gemiler"),"pin tab");
        sh.Close();await Task.Delay(190);sh=new Shell(path);sh.Show();await Task.Delay(600);
        Check(Btn(Tabs(),"Gemiler").ContextMenu!.Items.OfType<MenuItem>().Any(x=>Equals(x.Header,"Sabitlemeyi kaldır")),"pin and order persist across restart");
        Click(Btn(Tabs(),title));await Task.Delay(170);
        Call("CloseTab",chapter);await Task.Delay(150);sh.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=Key.T,KeyModifiers=KeyModifiers.Control|KeyModifiers.Shift});await Task.Delay(200);
        Check(Find<TextBox>(sh).Any(b=>b.Text==title),"reopen tab");
        Click(Btn(sh,"Tam pencere"));await Task.Delay(250);var board=Child();
        var props=Find<TextBox>(board).Select(x=>x.Text).ToArray();
        Check(props.Contains("Ada")&&props.Contains("Yolculuk")&&props.Contains("Bekliyor,Denizde"),"full board preserves filters");
        await Snap(board,"board");board.Close();await Task.Delay(180);
        void Mini()=>Call("OpenPanes",new[]{chapter},true,false,null);
        Mini();await Task.Delay(260);var mini=Child();
        Check(!Find<TextBox>(mini).Any(x=>x.Text?.Contains("ViewType")==true),"compact embedded view in mini");
        var a=Find<TextBox>(mini).First(x=>x.Text?.StartsWith("Dalgalar")==true);
        a.Focus();a.Text="Mini metni";sh.Activate();await Task.Delay(150);
        var main=Find<TextBox>(sh).First(x=>x.Text?.StartsWith("Limanın")==true);
        main.Focus();main.Text="Ana metin";await Task.Delay(600);mini.Close();await Task.Delay(200);
        var saved=data().Load(chapter);
        Check(saved.Blocks[1].Text=="Ana metin" && saved.Blocks[3].Text=="Mini metni","switching preserves both edits");
        Mini();await Task.Delay(300);mini=Child();
        data().Save(saved with {Title="Yeni sürüm"});
        Find<TextBox>(mini).Single(x=>x.Text=="Mini metni").Text="Çakışan taslak";
        mini.Close();await Task.Delay(200);
        Check(mini.IsVisible,"pending conflict prevents close");
        Click(Btn(mini,"Taslağı ayrı kaydet"));await Task.Delay(210);
        Check(data().List().Any(p=>p.Title.EndsWith("Taslak") && data().Load(p.Id).Blocks[3].Text=="Çakışan taslak"),"separate draft recovery");
        mini.Close();await Task.Delay(220);
        Call("AtlasMenuAction");await Task.Delay(330);var atlas=Child();
        atlas.Width=830;atlas.Height=570;await Task.Delay(200);Click(Btn(atlas,"Önizle"));await Snap(atlas,"atlas");
        Check(Btn(atlas,"Sayfayı aç").IsEffectivelyVisible,"preview uses page label");
        Find<ComboBox>(atlas).First(x=>x.Items.Count>10).SelectedIndex=4;await Task.Delay(200);
        Check(!Find<Button>(atlas).Any(b=>AutomationProperties.GetName(b)=="Sayfayı aç" && b.IsEffectivelyVisible),"matrix clears previous preview");
        atlas.Close();await Task.Delay(180);
        foreach(bool encrypted in new[]{false,true})
        {
            Call("ChangePasswordDialog");await Task.Delay(240);var dialog=Child();
            var dest=Path.Combine(Preferences.Folder,"copy-"+encrypted+".atrament");
            Find<TextBox>(dialog).Single(x=>x.Name=="DestinationPath").Text=dest;
            Find<CheckBox>(dialog).First().IsChecked=encrypted;
            string? pass=encrypted?"Kuzey ve Güney 123":null;
            if(encrypted)foreach(var f in Find<TextBox>(dialog).Where(x=>x.PasswordChar=='●'))f.Text=pass;
            Click(Find<Button>(dialog).Single(x=>x.Name=="ConfirmDestination"));await Task.Delay(230);
            using var check=Workspace.OpenReadOnly(dest,pass);
            Check(check.IsEncrypted==encrypted && check.Load(chapter).Title=="Yeni sürüm","save copy encrypted="+encrypted);
        }
        Call("RollingBackupNow");Call("BackupList");await Task.Delay(200);
        Check(Find<TextBox>(Child()).Any(b=>File.Exists(b.Text)),"backup history offers existing copy");
        Child().Close();await Task.Delay(120);
        Call("UpdateDialog");await Task.Delay(230);
        Check(Find<TextBlock>(Child()).Any(x=>x.Text?.Contains("0.9.8 Preview")==true),"updates shows active version");
        Child().Close();await Task.Delay(100);
        Call("GoHome");await Snap(sh,"home");
        Click(Btn(sh,"Çalışma alanı oluştur"));await Task.Delay(250);
        var create=Child();Find<CheckBox>(create).First().IsChecked=true;
        await Snap(create,"create");
        Check(Find<TextBox>(create).Any(x=>x.Name=="NewPassword" && x.IsEffectivelyVisible),"unified creation form");
        var newFile=Path.Combine(Preferences.Folder,"protected-new.atrament");
        var secret="Ada Kuzey Kayalıkları";
        Find<TextBox>(create).First(x=>x.Name=="DestinationPath").Text=newFile;
        foreach(var field in Find<TextBox>(create).Where(x=>x.PasswordChar=='●'))field.Text=secret;
        Click(Find<Button>(create).First(x=>x.Name=="ConfirmDestination"));await Task.Delay(250);
        Check(data().IsEncrypted && data().FilePath==newFile,"encrypted creation opens workspace");
        sh.Close();
        using var reopened=Workspace.OpenReadOnly(newFile,secret);
        Check(reopened.List().Count==1,"new encrypted workspace reopens");
    }
}
