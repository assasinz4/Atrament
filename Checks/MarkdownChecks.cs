using System.Text;
using Atrament.Core;

internal static class MarkdownChecks
{
    public static void Run(string root)
    {
        static void Assert(bool ok,string note)
        {
            if(!ok)throw new Exception(note);
            Console.WriteLine("PASS markdown "+note);
        }
        const string input="""
            ### Kıyı

            Bir **söz** ve _italik_, ~~eski~~, `not`, [belge](https://example.org/p).

            - bir
            - iki
            1. ilk
            - [x] bitti
            > Alıntı

            ```cs
            **sabit**
            satır
            ```

            | A | B |
            | --- | :---: |
            | 1 | 2 |
            """;
        var imported=NativeImport.Read("test.MARKDOWN",Encoding.UTF8.GetBytes(input),false).Content;
        var b=imported.Blocks;
        Assert(b.Count==9 && b.All(x=>x.Kind!=BlockTypes.Markdown)&&b[0] is {Kind:BlockTypes.Heading,Layout.Level:3,Text:"Kıyı"},"native import, depth, no preview block");
        Assert(b[1].Text=="Bir söz ve italik, eski, not, belge." && b[1].Spans.Select(s=>s.Style).SequenceEqual(
            [StyleFlags.Bold,StyleFlags.Italic,StyleFlags.Strike,StyleFlags.Code])&&b[1].Urls?.Single().Url=="https://example.org/p","inline runs and URL");
        Assert(b[2].Layout?.Marker=="-" && b[4].Layout?.Marker=="1." && b[5] is {Kind:BlockTypes.Task,Done:true} &&
            b[6] is {Kind:BlockTypes.Quote,Text:"Alıntı"},"unordered and numbered lists, task, quote");
        Assert(b[7].Layout?.Fence=="cs" && b[7].Text=="**sabit**\nsatır" && b[7].Spans.Count==0 &&
            b[8].Kind==BlockTypes.Sheet && Sheet.Parse(b[8].Text)[1,1]=="2","literal code and native table");
        var runs=MarkdownDocument.Line(@"😀 **bold *inner*** and \*escaped\*");
        Assert(runs.Text=="😀 bold inner and *escaped*"&&runs.Spans[1].Style==(StyleFlags.Bold|StyleFlags.Italic),"Unicode offsets, nested emphasis and escapes");
        Assert(MarkdownDocument.Line("[bad](javascript:alert(1))").Urls==null,"no active links for unsupported schemes");
        Assert(MarkdownDocument.Source(b[1]).Contains("_italik_"),"source spelling retained");
        var edited=b[1].Edit("Yeni "+b[1].Text);
        var rewritten=MarkdownDocument.Line(MarkdownDocument.Source(edited));
        Assert(rewritten.Text==edited.Text&&rewritten.Spans.SequenceEqual(edited.Spans)&&rewritten.Urls!.Single()==edited.Urls!.Single(),"edit and regenerate source");
        var old=Block.New(BlockTypes.Markdown) with {Text=input};
        var p=Page.New() with {Blocks=[old]};
        var expanded=MarkdownDocument.Expand(p);
        Assert(old.Id==expanded.Blocks.First().Id && expanded.Blocks.Select(x=>x.Id).SequenceEqual(MarkdownDocument.Expand(p).Blocks.Select(x=>x.Id)),"stable legacy targets");
        var untouched=Block.New().Edit("Doğal metin");
        var original=untouched.Mark(0,5,Guid.NewGuid()) with {Layout=new(Note:"n")};
        var changed=MarkdownDocument.Apply(original,MarkdownDocument.Line("**Doğal** metin"));
        Assert(changed.Id==original.Id&&changed.References.Single()==original.References.Single()&&changed.Layout?.Note=="n","native identity, explicit links and notes retained");
        var mixed=Block.New().Edit("bir iki").Toggle(0,4,StyleFlags.Bold).Toggle(4,7,StyleFlags.Italic);
        var restored=MarkdownDocument.Line(MarkdownDocument.Source(mixed));
        Assert(restored.Text==mixed.Text&&restored.Spans.SequenceEqual(mixed.Spans),"adjacent rich runs and spaces");
        Assert(MarkdownDocument.Parse(@"$x^2$").Single().Text=="x²","editable formula shorthand");
        var path=Path.Combine(root,"markdown.atrament");
        using(var w=Workspace.Create(path,"MD")){
            var saved=w.Save(expanded);
            var copy=Office.Read(".md",Office.Write(".md",saved));
            Assert(copy.Blocks.Select(x=>x.Text).SequenceEqual(b.Select(x=>x.Text)),"Markdown export and reimport");
        }
        using(var w=Workspace.Open(path)){
            var saved=w.Load(p.Id);
            Assert(saved.Blocks[1].Spans.Count==4 && saved.Blocks[0].Layout?.Level==3 && saved.Blocks[5].Done,"native reopen");
        }
    }
}
