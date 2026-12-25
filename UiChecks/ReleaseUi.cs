using Atrament.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Text;
using Page=Atrament.Core.Page;

namespace Atrament.UiChecks;

internal static class ReleaseUi
{
    private static byte[] Fixture()
    {
        const string stream="BT /F1 20 Tf 50 710 Td (Atrament passage) Tj ET\n";
        string[] objects=["<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {stream.Length} >>\nstream\n{stream}endstream","<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"];
        var pdf="%PDF-1.4\n";
        string offsets="xref\n0 6\n0000000000 65535 f \n";
        for(int i=0;i<objects.Length;i++)
        {
            offsets+=$"{pdf.Length:D10} 00000 n \n";
            pdf+=$"{i+1} 0 obj\n{objects[i]}\nendobj\n";
        }
        return Encoding.ASCII.GetBytes(pdf+offsets+$"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{pdf.Length}\n%%EOF");
    }
    private static void Assert(bool value,string name)
    {
        if(!value)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    private static IEnumerable<T> Find<T>(Window window)=>window.GetVisualDescendants().OfType<T>();
    private static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static Button ButtonNamed(Window window,string label)=>Find<Button>(window).First(b=>AutomationProperties.GetName(b)==label);
    private static void Item(IEnumerable<object?> entries,string name)=>entries.OfType<MenuItem>().First(x=>Equals(x.Header,name))
        .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    private static TextBox Body(Window window)=>Find<TextBox>(window).First(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any());
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        var path=Path.Combine(Preferences.Folder,"release.atrament");
        Page a,b;
        using(var work=Workspace.Create(path,"Release"))
        {
            a=work.Save(Page.New() with {Title="Alpha",Blocks=[Block.New().Edit("One")]});
            a=work.Attach(a,"proof.pdf",Fixture());
            b=work.Save(Page.New() with {Title="Beta",Blocks=[Block.New().Edit("Two"),Block.New(BlockTypes.Sheet).Edit("7\t=A1+1")]});
        }
        new Preferences(StartHome:false,Path:path,LastPage:a.Id,Spelling:"off").Write();
        var window=new Shell(path);window.Show();await Task.Delay(600);
        Button Tree(string name)=>Find<Button>(window).First(x=>AutomationProperties.GetName(x)==name && x.ContextMenu!=null &&
            x.ContextMenu.Items.OfType<MenuItem>().Any(m=>Equals(m.Header,"Yukarı taşı") || m.Header?.ToString()?.StartsWith("Yukarı")==true));
        void Key(Key key)=>window.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=key,KeyModifiers=KeyModifiers.Alt});
        Click(ButtonNamed(window,"Beta"));await Task.Delay(160);
        Key(Avalonia.Input.Key.Left);await Task.Delay(160);
        Assert(Body(window).Text=="One","Alt+Left restores previous page");
        Key(Avalonia.Input.Key.Right);await Task.Delay(160);
        Assert(Body(window).Text=="Two","Alt+Right restores next page");
        Item(Tree("Alpha").ContextMenu!.Items,"Mini düzenleyicide aç");await Task.Delay(350);
        var mini=life.Windows.Single(x=>x!=window);
        Body(mini).Text="Changed";await Task.Delay(200);mini.Close();
        Click(ButtonNamed(window,"Alpha"));await Task.Delay(250);
        Assert(Body(window).Text=="Changed","mini editor changes stored on intended page");
        void Organize(string name)=>Item(((MenuFlyout)ButtonNamed(window,"Sayfayı düzenle").Flyout!).Items,name);
        Organize("Salt okunur yap");await Task.Delay(240);
        Assert(Body(window).IsReadOnly,"page protection reaches text fields");
        Click(ButtonNamed(window,"Düzenlemeye aç"));await Task.Delay(240);
        Click(ButtonNamed(window,"PDF ve notlar"));await Task.Delay(300);
        var pdf=life.Windows.SingleOrDefault(x=>x.Title=="proof.pdf");
        if(pdf==null)throw new Exception("PDF failed "+string.Join(" ",Find<TextBlock>(window).Select(x=>x.Text)));
        Assert(Find<TextBox>(pdf).Any(x=>x.Text?.Contains("Atrament passage")==true) && Find<Image>(pdf).Any(x=>x.Source!=null),
            "local PDF renderer and passage text");
        var paper=Find<Canvas>(pdf).Single(x=>x.Children.OfType<Image>().Any());
        using(var pointer=new Pointer(31,PointerType.Mouse,true))
        {
            paper.RaiseEvent(new PointerPressedEventArgs(paper,pointer,paper,new Point(50,60),0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),0,1));
            paper.RaiseEvent(new PointerReleasedEventArgs(paper,pointer,paper,new Point(200,90),1,
                new PointerPointProperties(0,PointerUpdateKind.LeftButtonReleased),0,MouseButton.Left));
        }
        pdf.Close();await Task.Delay(180);
        foreach(var label in new[]{"Kesintisiz görünüm","Yan yana aç"})
        {
            Item(Tree("Alpha").ContextMenu!.Items,label);await Task.Delay(240);
            var select=life.Windows.Single(x=>x!=window);
            Find<CheckBox>(select).First(x=>x.Content as string=="Beta").IsChecked=true;
            Click(ButtonNamed(select,"Kaydet"));await Task.Delay(350);
            var panes=life.Windows.Single(x=>x!=window);
            var texts=Find<TextBox>(panes).Where(x=>x.GetVisualDescendants().OfType<RichPresenter>().Any()).ToArray();
            Assert(texts.Length==2 && texts[0].Text=="Changed" && Find<GridSplitter>(panes).Any()==label.StartsWith("Yan"),label);
            texts[1].Text="Edited "+label;
            var cell=Find<TextBox>(panes).First(x=>ToolTip.GetTip(x)?.ToString()=="A1");
            cell.Focus();cell.Text="16";
            Assert(Find<TextBox>(panes).Any(x=>ToolTip.GetTip(x)?.ToString()=="B1" && x.Text=="17"),"secondary view sheet calculation");
            await Task.Delay(150);panes.Close();await Task.Delay(160);
        }
        var field=Body(window);field.Focus();field.CaretIndex=4;
        window.Close();
        window=new Shell(path);window.Show();await Task.Delay(650);
        Assert(Body(window).CaretIndex==4 && Find<Button>(window).Count(x=>AutomationProperties.GetName(x)=="Beta")==2,
            "reopen restores cursor and two open tabs");
        field=Body(window);
        field.Focus();field.SelectionStart=0;field.SelectionEnd=4;
        field.RaiseEvent(new KeyEventArgs {RoutedEvent=InputElement.KeyDownEvent,Key=Avalonia.Input.Key.Apps});
        await Task.Delay(160);
        Item(field.ContextMenu!.Items,"Sayfaya aktar…");field.ContextMenu.Close();await Task.Delay(250);
        var extract=life.Windows.Single(x=>x!=window);
        var choices=Find<ComboBox>(extract).ToArray();
        choices.Last().SelectedIndex=1;
        Click(ButtonNamed(extract,"Kaydet"));await Task.Delay(350);
        Assert(!extract.IsVisible && Find<Button>(window).Any(x=>AutomationProperties.GetName(x)=="Chan"),"selection extraction through context menu");
        Click(ButtonNamed(window,"Chan"));await Task.Delay(300);
        Assert(Body(window).Text=="Chan" && Find<TextBlock>(window).Any(x=>x.Text=="Changed"),"source context in backlinks");
        window.Close();
        using var db=Workspace.Open(path);
        Assert(db.Load(a.Id).Blocks.First().Text=="Changed" && db.Load(b.Id).Blocks.First().Text=="Edited Yan yana aç" &&
            db.Load(b.Id).Blocks.Last().Text=="16\t=A1+1","independent pane edits");
        Assert(db.Marks(a.Blocks[^1].Id,1).Single().Kind=="highlight","pointer-created PDF highlight persisted");
    }
}
