using Atrament.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Atrament.UiChecks;

internal static class EditorFlowChecks
{
    private static void Press(Control target,Key key,KeyModifiers modifiers=0) =>
        target.RaiseEvent(new KeyEventArgs {RoutedEvent=InputElement.KeyDownEvent,Key=key,KeyModifiers=modifiers});

    private static void Click(Control control, bool right=false,Point? position=null)
    {
        using var pointer=new Pointer(42,PointerType.Mouse,true);
        var p=position??new Point(5,6);
        control.RaiseEvent(new PointerPressedEventArgs(control,pointer,control,p,1,
            new PointerPointProperties(right?RawInputModifiers.RightMouseButton:RawInputModifiers.LeftMouseButton,
                right?PointerUpdateKind.RightButtonPressed:PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1));
        control.RaiseEvent(new PointerReleasedEventArgs(control,pointer,control,p,2,
            new PointerPointProperties(0,right?PointerUpdateKind.RightButtonReleased:PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None,right?MouseButton.Right:MouseButton.Left));
    }

    public static async Task Run()
    {
        var en=new Spelling("en");
        var tr=new Spelling("tr");
        var miss=await en.Check("hello world speling",default);
        Assert(miss.Length==1 && miss[0].Text=="speling" && (await en.Suggestions("speling")).Contains("spelling"),
            "English dictionary and suggestions");
        var errors=await tr.Check("merhaba kitap merhabaa",default);
        Assert(errors.Length==1 && errors[0].Text=="merhabaa","Turkish offline dictionary");
        tr.Accept("merhabaa",false);
        Assert((await tr.Check("merhabaa",default)).Length==0 && (await new Spelling("tr").Check("merhabaa",default)).Length==1,
            "session ignore");
        en.Accept("speling",true);
        Assert((await new Spelling("en").Check("speling",default)).Length==0,"persistent language dictionary");

        var path=Path.Combine(Preferences.Folder,"flow.atrament");
        Guid id;
        using(var workspace=Workspace.Create(path,"Flow"))
        {
            id=workspace.Save(Atrament.Core.Page.New() with {
                Title="Draft", Blocks=[Block.New().Edit("Ada Ada merhabaa"),Block.New(BlockTypes.Sheet)] }).Id;
        }
        var window=new Shell(path);
        window.Show();
        await Task.Delay(750);
        IEnumerable<T> Find<T>()=>window.GetVisualDescendants().OfType<T>();
        TextBox[] Body()=>Find<TextBox>().Where(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any()).ToArray();
        TextBox Cell(string name)=>Find<TextBox>().Single(x=>AutomationProperties.GetName(x)==name);
        var box=Body().Single();
        Assert(Find<TextBlock>().Any(x=>x.Text=="Sayfa bilgileri"),"contextual panel default");
        var overlay=box.GetVisualDescendants().OfType<TextMarks>().Single();
        for(int i=0;i<60 && overlay.LastChecked==null;i++)await Task.Delay(50);
        Assert(overlay.Errors.Any(x=>x.Text=="merhabaa"),"spelling overlay");
        box.Focus();box.SelectionStart=0;box.SelectionEnd=3;
        Click(box,true);
        await Task.Delay(200);
        var menu=box.ContextMenu!;
        Assert(menu.IsOpen && menu.Items.OfType<MenuItem>().Any(x=>Equals(x.Header,"Mevcut sayfaya bağla")),
            $"right-click selection menu open={menu.IsOpen} selected={box.SelectedText} items={menu.Items.Count}");
        var clipper=menu.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,"Web Clipper"));
        var tools=(MenuFlyout)Find<Button>().Single(x=>AutomationProperties.GetName(x)=="Araçlar  ⌄").Flyout!;
        Assert(!tools.Items.OfType<MenuItem>().Any(x=>Equals(x.Header,"Web kırpıcı") || Equals(x.Header,"Web Clipper")),
            "Web Clipper removed from the top-right Tools menu");
        clipper.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Close();
        var desktop=(Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
        Window? clipperWindow=null;
        for(int i=0;i<25 && clipperWindow==null;i++)
        {
            await Task.Delay(40);
            clipperWindow=desktop.Windows.FirstOrDefault(w=>w.Title=="Web Clipper");
        }
        Assert(clipperWindow?.IsVisible==true,"Web Clipper opens from the selection context menu");
        clipperWindow!.Close();
        await Task.Delay(100);
        box.Focus();box.SelectionStart=0;box.SelectionEnd=3;
        Click(box,true);
        await Task.Delay(150);
        var entry=menu.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,"Varlık türü ata"));
        var person=entry.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,"Karakter"));
        person.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Close();
        await Task.Delay(250);
        Assert(Find<Button>().Any(x=>AutomationProperties.GetName(x)=="Ada"),"entity navigation");
        Click(Find<Border>().Single(x=>x.Name=="AfterSheet"));
        await Task.Delay(100);
        Assert(Body().Length==2 && Body()[1].IsFocused,"blank click creates paragraph");
        Press(Body()[1],Key.Z,KeyModifiers.Control);
        await Task.Delay(200);
        Assert(Body().Length==1,"post-table paragraph undo");
        Cell("A6").Focus();
        Press(Cell("A6"),Key.Enter);
        await Task.Delay(150);
        Assert(Body().Length==2 && Body()[1].IsFocused,"last row Enter exits to paragraph");
        Body()[1].Text="FirstSecond";
        Body()[1].CaretIndex=5;
        Press(Body()[1],Key.Enter);
        await Task.Delay(150);
        Assert(Body().Length==3 && Body()[1].Text=="First" && Body()[2].Text=="Second" && Body()[2].IsFocused,
            "paragraph split after table");
        Press(Cell("B1"),Key.Enter,KeyModifiers.Control);
        Assert(Body().Length==3 && Body()[1].IsFocused,"Ctrl+Enter reuses paragraph");
        Cell("D6").Focus();
        Press(Cell("D6"),Key.Tab);
        Assert(Body()[1].IsFocused,"final Tab exits grid");
        Cell("A1").Focus();
        Click(Find<Border>().Single(x=>x.Name=="AfterSheet"));
        Assert(Body().Length==3 && Body()[1].IsFocused,"post-table click reuses existing paragraph");
        var last=Body()[2];
        last.Focus();
        last.CaretIndex=last.Text!.Length;
        Press(last,Key.Enter,KeyModifiers.Shift);
        Assert(Body().Length==3 && last.Text!.EndsWith('\n'),"Shift+Enter keeps soft break in same paragraph");
        last.Text="merhabaa";
        await Task.Delay(600);
        Click(last,true);
        await Task.Delay(900);
        var fixes=last.ContextMenu!.Items.OfType<MenuItem>().ToArray();
        Assert(fixes.Any(x=>x.Header as string=="Bu oturumda yoksay") && fixes.Any(x=>x.Header as string=="Sözlüğe ekle"),
            "spelling menu actions");
        var correction=fixes.FirstOrDefault(x=>x.Header as string=="merhaba");
        Assert(correction!=null,"dictionary suggestion in right-click menu");
        correction!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        last.ContextMenu.Close();
        Assert(last.Text=="merhaba","spelling change in place");
        Find<Button>().Single(x=>ToolTip.GetTip(x)?.ToString()=="Sayfa bilgileri").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Close();
        var again=new Shell(path);
        again.Show();await Task.Delay(350);
        Assert(!again.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Sayfa bilgileri"),"contextual panel choice persisted");
        again.Close();
        using var db=Workspace.Open(path);
        var saved=db.Load(id);
        Assert(saved.Parent==null && saved.Blocks.Count==4 && saved.Blocks.First().References.Count==1 &&
            db.Load(saved.Blocks.First().References[0].Target).Info.Kind=="Karakter","flow persisted without nesting or extra links");
        await ToolbarCheck();
        await WritingCheck();
    }

    private static async Task WritingCheck()
    {
        var path=Path.Combine(Preferences.Folder,"empty-document.atrament");
        using(var db=Workspace.Create(path,"Writing"))db.Save(Atrament.Core.Page.New());
        var window=new Shell(path);
        window.Show();await Task.Delay(400);
        IEnumerable<T> Find<T>()=>window.GetVisualDescendants().OfType<T>();
        TextBox[] Body()=>Find<TextBox>().Where(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any()).ToArray();
        Border End()=>Find<Border>().Single(x=>x.Name=="DocumentEnd");
        int Hints()=>Find<TextBlock>().Count(x=>x.IsVisible && x.Text is "Yazmaya başlayın…" or "Start writing…");
        var scroll=Find<ScrollViewer>().Single(x=>x.Name=="DocumentScroll");
        var title=Find<TextBox>().Single(x=>x.FontSize==33);
        Assert(Hints()==1 && !scroll.GetVisualDescendants().OfType<Button>().Any(x=>Equals(ToolTip.GetTip(x),"Metin")),
            "one writing prompt on a new page and no trailing add button");
        Click(End());
        Assert(Body().Single().IsFocused,"click below an empty page reuses the first paragraph");
        title.Text="Başlık";
        Assert(Hints()==0,"a title alone hides the writing prompt");
        title.Text="";
        Assert(Hints()==1,"clearing the title restores the prompt on an empty page");
        var first=Body().Single();
        first.Text="Ada";
        Assert(Hints()==0,"typing hides the prompt immediately");
        first.Text="";
        Assert(Hints()==1,"clearing the only paragraph restores the prompt");
        first.Text="Ada";first.CaretIndex=0;
        Press(first,Key.Enter);await Task.Delay(80);
        Assert(Hints()==0 && Body().Length==2 && Body()[0].Text=="" && Body()[1].Text=="Ada",
            "no prompt before existing text");
        scroll=Find<ScrollViewer>().Single(x=>x.Name=="DocumentScroll");
        var below=End().TranslatePoint(new Point(8,End().Bounds.Height+40),scroll)!.Value;
        Click(scroll,position:below);
        await Task.Delay(90);
        Assert(Body().Length==3 && Body()[2].IsFocused && Hints()==0,"blank viewport click focuses a clean trailing line");
        Click(End());Click(End());
        Assert(Body().Length==3 && Body()[2].IsFocused,"repeated clicks do not append extra paragraphs");
        Body()[2].Text="Son";Body()[2].CaretIndex=0;
        Press(Body()[2],Key.Enter);await Task.Delay(80);
        Assert(Body().Length==4 && Body()[2].Text=="" && Hints()==0,"blank paragraphs stay empty between text");
        window.Close();
    }

    private static async Task ToolbarCheck()
    {
        var path=Path.Combine(Preferences.Folder,"toolbar.atrament");
        Guid id;
        using(var db=Workspace.Create(path,"Toolbar"))
            id=db.Save(Atrament.Core.Page.New() with {Title="Long page",Blocks=Enumerable.Range(1,45)
                .Select(i=>Block.New().Edit("Paragraph "+i)).ToArray()}).Id;
        var window=new Shell(path);
        window.Show();await Task.Delay(500);
        IEnumerable<T> Find<T>()=>window.GetVisualDescendants().OfType<T>();
        ScrollViewer Scroll()=>Find<ScrollViewer>().Single(x=>x.Name=="DocumentScroll");
        Button Tool(string tip)=>Find<Button>().Single(x=>Equals(ToolTip.GetTip(x),tip));
        double Top(Control c)=>c.TranslatePoint(default,window)!.Value.Y;
        var bold=Tool("Kalın · Ctrl+B");
        var menu=Tool("Sayfayı düzenle");
        var title=Find<TextBox>().Single(x=>x.Text=="Long page");
        var positions=(Top(bold),Top(menu),Top(title));
        Scroll().ScrollToEnd();await Task.Delay(200);
        Assert(Scroll().Offset.Y>400 && Top(title)<positions.Item3-400 &&
            Top(bold)==positions.Item1 && Top(menu)==positions.Item2,
            "formatting and page actions stay visible while the document title scrolls");
        var last=Find<TextBox>().Single(x=>x.Text=="Paragraph 45");
        last.Focus();last.SelectionStart=0;last.SelectionEnd=9;
        bold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(120);
        Assert(Scroll().Offset.Y>400 && Top(bold)==positions.Item1,"formatting near document end preserves scroll");
        window.Close();
        using var saved=Workspace.Open(path);
        Assert(saved.Load(id).Blocks.Last().Spans.Single().Style==StyleFlags.Bold,"fixed toolbar formats the selected paragraph");
    }

    private static void Assert(bool ok,string test)
    {
        if (!ok) throw new InvalidOperationException(test);
        Console.WriteLine("PASS "+test);
    }
}
