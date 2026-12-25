using Atrament.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Page=Atrament.Core.Page;
namespace Atrament.UiChecks;

internal static class LinksUi
{
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        void Check(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("PASS links "+what);}
        new Preferences(Spelling:"off").Write();
        var path=Path.Combine(Preferences.Folder,"links.atrament");
        var h=Block.New(BlockTypes.Heading).Edit("Sahil");
        var home=Block.New(BlockTypes.Heading).Edit("Giriş");
        Guid start;
        using(var w=Workspace.Create(path,"Notes"))
        {
            w.Save(Page.New() with {Title="Ada",Blocks=[h]});
            start=w.Save(Page.New() with {Title="Defter",Blocks=[home,Block.New().Edit("Bak ")]}).Id;
        }
        var shell=new Shell(path);shell.Show();await Task.Delay(470);
        IEnumerable<T> Find<T>()=>shell.GetVisualDescendants().OfType<T>();
        TextBox Body()=>Find<TextBox>().Last(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any());
        void Press(Control c,Key k,KeyModifiers m=0)=>c.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=k,KeyModifiers=m});
        void Type(string s){foreach(char c in s)Body().RaiseEvent(new TextInputEventArgs{RoutedEvent=InputElement.TextInputEvent,Text=c.ToString()});}
        void End(){var field=Body();field.Focus();field.CaretIndex=field.Text!.Length;}
        static async Task DispatchInput()
        {
            // The picker commits after the text presenter has processed the complete input event.
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(()=>{},Avalonia.Threading.DispatcherPriority.Background);
        }
        End();Type("[[");await Task.Delay(140);
        Check(Find<Border>().Any(x=>x.Name=="LinkSuggestions") && Find<TextBlock>().Any(x=>x.Text=="Ada"),"inline autocomplete after two brackets · "+Body().Text);
        Type("Ada#Sahil|Kıyı]]");await DispatchInput();
        Check(Body().Text=="Bak Kıyı","typed heading with alias · "+Body().Text);
        End();Type(" [[#Gir");await Task.Delay(110);Press(Body(),Key.Enter);await Task.Delay(120);
        Check(Body().Text=="Bak Kıyı Giriş","same-note heading picked by Enter · "+Body().Text);
        End();Type(" [[Yeni Sayfa]]");await DispatchInput();
        Check(Body().Text=="Bak Kıyı Giriş Yeni Sayfa","explicit new page · "+Body().Text);
        End();Press(Body(),Key.L,KeyModifiers.Control);await DispatchInput();
        Press(Body(),Key.Escape);await Task.Delay(120);
        Check(Body().Text=="Bak Kıyı Giriş Yeni Sayfa","cancel picker preserves content · "+Body().Text);
        var b=Body();b.Focus();b.SelectionStart=0;b.SelectionEnd=3;
        Press(b,Key.L,KeyModifiers.Control);await Task.Delay(80);
        Type("Ada");
        await Task.Delay(90);Press(Body(),Key.Enter);await Task.Delay(150);
        Check(Body().Text=="Bak Kıyı Giriş Yeni Sayfa","link selected text without replacing label · "+Body().Text);
        End();Type(" [[Ada");await Task.Delay(80);
        Press(Body(),Key.Tab);await Task.Delay(110);
        Check(Body().Text!.EndsWith("[[Ada#") && Find<TextBlock>().Any(x=>x.Text=="Ada#Sahil"),"Tab lists the selected note's headings");
        Press(Body(),Key.Escape);await Task.Delay(110);
        End();Type("[Kumsal](Ada.md#Sahil)");await Task.Delay(140);
        Check(Body().Text!.EndsWith(" Kumsal"),"typed relative Markdown link · "+Body().Text);
        T Get<T>(string name) where T:Control=>Find<T>().SingleOrDefault(x=>x.Name==name) ??
            throw new Exception("Missing "+name+" · "+string.Join(" / ",Find<TextBlock>().Where(t=>t.IsEffectivelyVisible).Select(t=>t.Text)));
        void Snapshot(string label)
        {
            if(Environment.GetEnvironmentVariable("ATRAMENT_UI_PREVIEW")!="1")return;
            var view=(Control)shell.Content!;
            using var image=new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)view.Bounds.Width,(int)view.Bounds.Height));
            image.Render(view);image.Save(Path.Combine("out","tabs-"+label+".png"));
        }
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var sidebar=Get<Border>("LeftSidebar");
        var refs=Get<ScrollViewer>("SidebarLinks");
        Check(sidebar.GetVisualDescendants().Contains(refs) && refs.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="GİDEN BAĞLANTILAR") &&
            refs.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="GELEN BAĞLANTILAR"),"both reference lists in the left sidebar");
        Check(Get<Button>("OpenLinkMap").GetVisualAncestors().Contains(sidebar),"graph command in left sidebar");
        Snapshot("page");
        Press(Body(),Key.G,KeyModifiers.Control);await Task.Delay(520);
        Snapshot("graph");
        Check(life.Windows.Count==1 && Get<Button>("LinkMapTab").IsEffectivelyVisible && Get<ListBox>("MapLinks").ItemCount>0,
            "graph in tab strip with navigable link list and no secondary window");
        Check(Get<Control>("NoteGraph").Bounds.Width>350 && shell.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text?.Contains("3 sayfa")==true),"global graph rendered");
        Get<Button>("GraphLocal").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(100);
        Check(Get<Slider>("GraphDepth").IsEffectivelyVisible,"local graph depth control");
        Get<CheckBox>("GraphHeadings").IsChecked=false;
        Get<TextBox>("GraphSearch").Text="title:Defter";
        await Task.Delay(380);
        Check(shell.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text?.Contains("1 sayfa")==true),"live graph search");
        Press(Get<TextBox>("GraphSearch"),Key.Tab,KeyModifiers.Control);await Task.Delay(140);
        Check(Body().Text!.Contains("Kıyı"),"Ctrl+Tab returns to the document");
        Click(Get<Button>("LinkMapTab"));await Task.Delay(170);
        Check(Get<TextBox>("GraphSearch").Text=="title:Defter" && !Get<CheckBox>("GraphHeadings").IsChecked!.Value,"map filters survive switching tabs");
        Click(Get<Button>("MoveMap"));await Task.Delay(240);
        var detached=life.Windows.Single(w=>w!=shell);
        Check(!Find<Button>().Any(b=>b.Name=="LinkMapTab") && Body().Text!.Contains("Kıyı") &&
            detached.GetVisualDescendants().Any(x=>x is Control {Name:"NoteGraph"}),"explicit detach moves the graph and restores the editor");
        Click(detached.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="MoveMap"));await Task.Delay(240);
        Check(life.Windows.Count==1 && Get<TextBox>("GraphSearch").Text=="title:Defter" && Get<Button>("LinkMapTab").IsEffectivelyVisible,"dock preserves graph state");
        var plot=Get<Control>("NoteGraph");
        using(var ptr=new Pointer(55,PointerType.Mouse,true))
        {
            var pos=new Point(plot.Bounds.Width/2,plot.Bounds.Height/2);
            plot.RaiseEvent(new PointerPressedEventArgs(plot,ptr,plot,pos,1,new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1));
            plot.RaiseEvent(new PointerReleasedEventArgs(plot,ptr,plot,pos,2,new PointerPointProperties(0,PointerUpdateKind.LeftButtonReleased),KeyModifiers.None,MouseButton.Left));
        }
        await Task.Delay(240);
        Check(!Find<Control>().Any(c=>c.Name=="NoteGraph") && Get<Button>("LinkMapTab").IsEffectivelyVisible &&
            Body().Text!.Contains("Kıyı"),"click graph node opens note and leaves graph tab available");
        var field=Body();
        var presenter=field.GetVisualDescendants().OfType<RichPresenter>().Single();
        var point=presenter.TranslatePoint(presenter.TextLayout.HitTestTextPosition(5).Center,field)!.Value;
        using(var ptr=new Pointer(63,PointerType.Mouse,true))
            field.RaiseEvent(new PointerPressedEventArgs(field,ptr,field,point,1,new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.Control,1));
        await Task.Delay(230);
        Check(Body().Text=="Sahil" && Body().IsFocused,"Ctrl-click opens and focuses the exact linked heading");
        Click(Get<Button>("LinkMapTab"));await Task.Delay(150);
        Press(Get<Control>("NoteGraph"),Key.F,KeyModifiers.Control);
        Check(Get<TextBox>("GraphSearch").IsFocused,"find targets graph search");
        Get<TextBox>("GraphSearch").Text="";
        await Task.Delay(350);
        var list=Get<ListBox>("MapLinks");
        list.SelectedIndex=0;await Task.Delay(150);
        Check(Find<TextBox>().Any(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any()) && life.Windows.Count==1,"link list opens target in editor");
        Press(Body(),Key.Left,KeyModifiers.Alt);await Task.Delay(220);
        Check(Get<Control>("NoteGraph").IsEffectivelyVisible,"back navigation returns to graph");
        shell.Close();await Task.Delay(110);
        shell=new Shell(path);shell.Show();await Task.Delay(470);
        Check(life.Windows.Count==1 && Get<Button>("LinkMapTab").IsEffectivelyVisible && Get<Control>("NoteGraph").IsEffectivelyVisible,
            "session reopens graph in the tab strip");
        Press(Get<Control>("NoteGraph"),Key.W,KeyModifiers.Control);await Task.Delay(140);
        Check(!Find<Button>().Any(b=>b.Name=="LinkMapTab") && Body().Text!=null,"Ctrl+W closes only graph and restores last page");
        Click(Get<Button>("OpenLinkMap"));await Task.Delay(180);
        Click(Get<Button>("OpenLinkMap"));await Task.Delay(180);
        Check(life.Windows.Count==1 && Find<Button>().Count(b=>b.Name=="LinkMapTab")==1 && Get<Control>("NoteGraph").IsEffectivelyVisible,
            "sidebar opens a single reusable map tab");
        shell.Width=940;await Task.Delay(200);
        Check(Get<Border>("LeftSidebar").IsEffectivelyVisible,"left graph list remains visible on a narrow window");
        shell.Close();await Task.Delay(100);
        using var saved=Workspace.Open(path);
        var links=saved.Load(start).Blocks[^1].References;
        Check(links.Count==5 && links[1].Destination==h.Id && links[2].Destination==home.Id && saved.Load(links[3].Target).Title=="Yeni Sayfa" && links[4].Destination==h.Id,"references and anchors persisted");
    }
}

