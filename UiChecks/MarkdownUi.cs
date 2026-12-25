using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Atrament.Core;
using Page=Atrament.Core.Page;
namespace Atrament.UiChecks;
internal static class MarkdownUi
{
    public static async Task Run()
    {
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
        var path=Path.Combine(Preferences.Folder,"flow-md.atrament");
        new Preferences(Spelling:"off").Write();
        var intro=Block.New().Edit("Giriş");
        var md=Block.New(BlockTypes.Markdown) with {Text="## Kıyı\n\nBir **dalga**\n- deniz\n- [ ] devriye"};
        var last=Block.New().Edit("Son");
        using(var w=Workspace.Create(path,"Kıyı"))w.Save(Page.New() with {Blocks=[intro,md,last]});
        var shell=new Shell(path);shell.Show();await Task.Delay(450);
        T[] Find<T>()=>shell.GetVisualDescendants().OfType<T>().ToArray();
        TextBox[] Body()=>Find<TextBox>().Where(x=>x.Name!="MarkdownLine"&&x.GetVisualDescendants().OfType<RichPresenter>().Any()).ToArray();
        TextBox[] Source()=>Find<TextBox>().Where(x=>x.Name=="MarkdownLine").ToArray();
        void Keypress(Control target,Key key,KeyModifiers m=0)=>target.RaiseEvent(new KeyEventArgs{
            RoutedEvent=InputElement.KeyDownEvent,Key=key,KeyModifiers=m});
        void Toggle()=>Find<Button>().Single(x=>x.Name=="MarkdownSource").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static void Type(TextBox box,string input)=>box.RaiseEvent(new TextInputEventArgs{RoutedEvent=InputElement.TextInputEvent,Text=input});
        Check(Body().Length==6&&Body()[1].Text=="Kıyı"&&Body()[2].Text=="Bir dalga"&&Body()[3].Text=="deniz"&&Body()[5].FontSize==Body()[2].FontSize,"legacy Markdown projected into ordinary editable fields");
        Check(Source().Length==0&&Find<Button>().All(x=>x.Content as string!="Önizleme"),"no source or preview boxes in normal view");
        Body()[0].Focus();Body()[0].CaretIndex=5;Keypress(Body()[0],Key.Right);
        Check(Body()[1].IsFocused&&Body()[1].CaretIndex==0,"right arrow enters Markdown heading");
        Body()[1].CaretIndex=2;Keypress(Body()[1],Key.Down);
        Check(Body()[2].IsFocused,"vertical navigation from a heading to formatted text");
        Body()[2].Text+="!";Body()[2].CaretIndex=10;
        Toggle();await Task.Delay(140);
        Check(Source().Length==6&&Source()[1].Text=="## Kıyı"&&Source()[2].Text!.Contains("**dalga"),"native content projects to editable source");
        Source()[2].Text="Bir **yelken**!";
        Keypress(Source()[2],Key.M,KeyModifiers.Control|KeyModifiers.Shift);await Task.Delay(140);
        Check(Body()[2].Text=="Bir yelken!"&&Body().Length==6,"source edits rendered without a separate preview");
        var lastBox=Body()[5];lastBox.Focus();lastBox.CaretIndex=3;
        Keypress(lastBox,Key.Enter);await Task.Delay(140);
        var next=Body()[6];next.Focus();Type(next,"#");Type(next,"#");Type(next," ");await Task.Delay(100);
        Check(Body()[6].FontSize==Body()[1].FontSize&&Body()[6].Text=="","typed heading shortcut");
        Type(Body()[6],"Gece");Keypress(Body()[6],Key.Enter);await Task.Delay(110);
        foreach(var c in "**kıyı**")Type(Body()[7],c.ToString());
        await Task.Delay(80);Type(Body()[7]," son");
        Check(Body()[7].Text=="kıyı son","typed emphasis disappears into editable text");
        shell.Close();await Task.Delay(120);
        using var saved=Workspace.Open(path);var blocks=saved.Load(saved.List().Single().Id).Blocks;
        Check(blocks.All(b=>b.Kind!=BlockTypes.Markdown)&&blocks[1].Id==md.Id&&blocks[2].Spans.Single().Length==6,"legacy identity and source edit survive close");
        Check(blocks[7].Spans.Single()==new SpanStyle(0,4,StyleFlags.Bold),"closing delimiter ends emphasis");
    }
}
