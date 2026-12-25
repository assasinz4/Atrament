using Atrament.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Automation;
using Page=Atrament.Core.Page;
namespace Atrament.UiChecks;

internal static class NineUi
{
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        void Check(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("PASS 0.9 "+what);}
        new Preferences(Spelling:"off").Write();
        var path=Path.Combine(Preferences.Folder,"test09.atrament");
        using(var w=Workspace.Create(path,"Studio"))
            w.Save(Page.New() with {Title="Deneme",Blocks=[Block.New().Edit("İlk su"),Block.New().Edit("Mavi Ev"),Block.New().Edit("Son gün")]});
        var shell=new Shell(path);shell.Show();await Task.Delay(500);
        IEnumerable<T> Find<T>()=>shell.GetVisualDescendants().OfType<T>();
        TextBox[] Body()=>Find<TextBox>().Where(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any()).ToArray();
        void Press(Control c,Key key,KeyModifiers m=KeyModifiers.Control)=>c.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=key,KeyModifiers=m});
        var first=Body()[0];var second=Body()[1];first.Focus();
        using(var pointer=new Pointer(69,PointerType.Mouse,true)){
            var p1=new Point(14,12);
            var p2=second.TranslatePoint(new Point(35,12),first)!.Value;
            first.RaiseEvent(new PointerPressedEventArgs(first,pointer,first,p1,1,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1));
            first.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,first,pointer,first,p2,2,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.Other),KeyModifiers.None));
            first.RaiseEvent(new PointerReleasedEventArgs(first,pointer,first,p2,3,
                new PointerPointProperties(0,PointerUpdateKind.LeftButtonReleased),KeyModifiers.None,MouseButton.Left));
            Check(first.SelectedText?.Length>0 && second.SelectedText?.Length>0,"mouse selection crosses paragraph boundary");
        }
        Press(first,Key.Escape,0);
        Body()[0].Focus();Press(Body()[0],Key.F);await Task.Delay(160);
        var find=Find<TextBox>().Single(x=>x.PlaceholderText=="Sayfada bul");
        find.Text="Mavi";await Task.Delay(150);Check(Body()[1].SelectedText=="Mavi","Ctrl+F highlights match");
        Press(find,Key.Escape,0);Body()[1].Focus();Press(Body()[1],Key.A);
        Check(Body().All(x=>x.SelectedText==x.Text),"Ctrl+A across paragraphs");
        Press(Body()[1],Key.Delete,0);await Task.Delay(140);
        Check(Body().Length==1&&Body()[0].Text=="","delete selected paragraphs");
        Press(Body()[0],Key.Z);await Task.Delay(140);
        Check(Body().Length==3,"selection undo");
        Body()[0].Focus();Press(Body()[0],Key.D3,KeyModifiers.Control|KeyModifiers.Alt);await Task.Delay(160);
        Check(Body()[0].FontSize==21,"heading level 3");
        foreach(string name in new[]{"Tuval ve çizim","Kanban","Grafikler","Sayfalı görünüm","Klavye kısayolları","Ses kaydı","Hatırlatıcı ekle","Yer imleri ve hatırlatıcılar","Kaynakça oluştur","Paragraf ve dipnot"})
        {
            var menu=(MenuFlyout)Find<Button>().Single(x=>AutomationProperties.GetName(x)=="Araçlar  ⌄").Flyout!;
            var item=menu.Items.OfType<MenuItem>().First(x=>x.Header?.ToString()?.StartsWith(name)==true);
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));await Task.Delay(180);
            var dlg=life.Windows.SingleOrDefault(x=>x!=shell);
            if(dlg==null)throw new Exception(name+" "+string.Join(" ",Find<TextBlock>().Select(x=>x.Text).Where(x=>x!=null&&x.Length>20)));
            Check(dlg.IsVisible,name);
            void Click(string label)=>dlg.GetVisualDescendants().OfType<Button>().First(x=>AutomationProperties.GetName(x)==label)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(name=="Tuval ve çizim"){
                dlg.GetVisualDescendants().OfType<TextBox>().First(x=>x.PlaceholderText=="Not veya etiket").Text="Kıyı";
                Click("+ Kart");await Task.Delay(120);
                Check(dlg.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Kıyı"),"added canvas card");Click("Kaydet");
            }
            else if(name=="Klavye kısayolları"){
                dlg.GetVisualDescendants().OfType<TextBox>().First(x=>x.Text=="Ctrl+F").Text="Ctrl+Shift+F";
                Click("Kaydet");await Task.Delay(150);
                Check(Preferences.Read().Shortcuts?["find"]=="Ctrl+Shift+F","shortcut persists");
                Body()[0].Focus();Press(Body()[0],Key.F,KeyModifiers.Control|KeyModifiers.Shift);await Task.Delay(100);
                var input=Find<TextBox>().Single(x=>x.PlaceholderText=="Sayfada bul");
                Check(input.IsVisible,"custom shortcut dispatch");Press(input,Key.Escape,0);
            }
            else dlg.Close();await Task.Delay(120);
        }
        shell.Close();await Task.Delay(150);
        using var check=Workspace.Open(path);
        Check(check.Load(check.List().Single().Id).Blocks[0].Layout?.Level==3,"saved heading survives close");
        Check(check.Load(check.List().Single().Id).Blocks[0].Layout?.Canvas?.Cards.Single().Label=="Kıyı","canvas UI save survives close");
    }
}
