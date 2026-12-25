using Atrament.Core;
using System.Text;

static class ReleaseChecks
{
    public static void Run(string file)
    {
        static void Assert(bool test,string name)
        {
            if(!test)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        using var w=Workspace.Create(file,"0.7");
        var rich=Interchange.Html("<h1>Başlık</h1><p>Start <b><i>red</i></b> <a href='https://example.org'>link</a> red</p><table><tr><td>5</td><td>=A1+2</td></tr></table>");
        var p=w.Save(Page.New() with {Title="Article",Blocks=rich.Blocks});
        var b=w.Load(p.Id).Blocks[1];
        Assert(b.Text=="Start red link red" && b.Urls!.Single().Start==10 && b.Spans.Single().Style==(StyleFlags.Bold|StyleFlags.Italic),"HTML table, nested styles and explicit hyperlink persistence");
        var doc=Office.Read(".docx",Office.Write(".docx",p));
        Assert(doc.Blocks[0].Kind==BlockTypes.Heading && doc.Blocks[1].Text==b.Text && doc.Blocks[1].Urls!.Single().Url==b.Urls![0].Url &&
            doc.Blocks[1].Spans.SequenceEqual(b.Spans) && doc.Blocks[2].Text==p.Blocks[2].Text,"DOCX heading, Unicode, formatting, link and table round trip");
        var workbook=Office.Read(".xlsx",Office.Write(".xlsx",p));
        var clip=Encoding.UTF8.GetString(Interchange.ClipboardHtml(b));
        var first=clip.IndexOf("<!--StartFragment-->",StringComparison.Ordinal);
        if(first>=0)clip=clip[(first+20)..clip.IndexOf("<!--EndFragment-->",StringComparison.Ordinal)];
        var pasted=Interchange.Html(clip).Blocks.Single();
        Assert(pasted.Text==b.Text && pasted.Spans.SequenceEqual(b.Spans) && pasted.Urls!.Single()==b.Urls![0],"clipboard HTML projection preserves formatting and URLs");
        var image=Interchange.Html("<img src='data:image/png;base64,AQIDBA=='><img src='https://example.org/unopened.png'>");
        var target=w.Save(Page.New());
        var imagePage=w.Import(target with {Blocks=image.Blocks},image);
        Assert(w.ReadAsset(imagePage.Blocks.Single()).SequenceEqual(new byte[]{1,2,3,4}),"embedded clipboard asset stored and external image ignored");
        Assert(workbook.Blocks[1].Text==p.Blocks[2].Text,"XLSX formula and numeric cells round trip");
        Assert(Office.Read(".txt",Encoding.UTF8.GetBytes("A\r\nB")).Blocks.Count==2 &&
            Office.Read(".md",Office.Write(".md",p)).Blocks[0] is {Kind:BlockTypes.Heading,Text:"Başlık"},"text lines and Markdown headings");
        var grid=Interchange.PasteRange(new Sheet(1,1),Sheet.Parse("1\t2\n3\t4"),1,1);
        Assert(grid[2,2]=="4" && grid.Width==3 && grid[0,0]=="","paste a rectangular range with expansion");
        var literals=Page.New() with {Blocks=[Block.New(BlockTypes.Sheet).Edit("red\t=red\nred\tblue")]};
        var hits=Batch.Matches(literals,"red").ToArray();
        Assert(hits.Length==2 && hits.Last().Context.StartsWith("A2") &&
            Batch.Replace(literals,"red","blue").Blocks.Single().Text=="blue\t=red\nblue\tblue","cell matches leave formula text intact");
        var selected=Batch.Matches(p,"red").Last();
        var plan=w.PreviewBatch(new HashSet<Guid>{p.Id},x=>Batch.Replace(x,"red","blue",(id,offset)=>selected.Block==id && selected.Start==offset));
        var undo=w.CommitBatch(plan);
        Assert(w.Load(p.Id).Blocks[1].Text=="Start red link blue","second occurrence only");
        w.CommitBatch(undo);p=w.Load(p.Id);
        var (source,dest)=w.Extract(p,1,1,null,"Extract",false,LeaveBehind.Link,6,9);
        var link=source.Blocks[1].References.Single();
        Assert(link.Destination==dest.Blocks[0].Id && dest.Blocks[0].Text=="red" && dest.Blocks[0].Spans.Single().Start==0 &&
            w.TextReferences(dest.Id).Single().Context==b.Text,"extract selection with style and contextual backlink");
        var split=source.Split(1,5,5);
        Assert(split.Blocks[2].References.Single().Destination==link.Destination &&
            split.Join(1).Blocks[1].Urls!.Single()==b.Urls!.Single(),"paragraph split and join preserve targets");
        var (old,newPage)=w.Extract(dest,0,1,null,"Moved",true,LeaveBehind.Live);
        Assert(old.Blocks[0].Kind==BlockTypes.Reference && w.ResolveBlock(new(dest.Id,link.Destination!.Value))!.Value.Page.Id==newPage.Id &&
            w.TextReferences(newPage.Id).Count(x=>x.Incoming)==2,"moved identity, live reference, updated inbound links");
        var cell=DocumentCommands.Reference(source.Id,source.Blocks[2].Id,"Value",true,"B1");
        var live=w.Save(Page.New() with {Blocks=[cell]});
        Assert(w.Load(live.Id).Blocks[0].References.Single().Locator=="B1","spreadsheet cell target survives save");
        var locked=w.Protect(live,true);
        bool denied=false;
        try{w.Save(locked with {Title="bad",Locked=false});}catch(InvalidOperationException){denied=true;}
        Assert(denied && w.PreviewBatch(new HashSet<Guid>{locked.Id},x=>x with {Title="bad"}).Changes.Count==0,"database lock survives stale flags and excludes batch edits");
        var unlocked=w.Protect(locked,false);
        var pdf=w.Attach(unlocked,"sample.pdf",[1,2]);
        var mark=new PdfMark(Guid.NewGuid(),pdf.Blocks[^1].Id,2,"highlight",0.2,0.3,0.1,0.1,"note","passage");
        w.AddMark(mark);pdf=w.Save(pdf with {Title="PDF"});
        Assert(w.Marks(mark.Block,2).Single()==mark && w.Marks(mark.Block,1).Count==0,"PDF annotation survives ordinary page writes");
        w.ExportJson(file+".json");
        using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(file+".json"));
        Assert(json.RootElement.GetProperty("pdf_marks")[0].GetProperty("x").GetDouble()==mark.X &&
            json.RootElement.GetProperty("blocks").EnumerateArray().Any(x=>x.GetProperty("urls").ValueKind==System.Text.Json.JsonValueKind.Array),
            "JSON preserves fractional annotation coordinates and structured URLs");
        var sample=Page.New() with {Blocks=[Block.New(BlockTypes.Heading),Block.New(),Block.New(BlockTypes.Heading),Block.New()]};
        var moved=DocumentCommands.MoveSection(sample,0,4);
        Assert(moved.Blocks[3]==sample.Blocks[1] && moved.Blocks[0]==sample.Blocks[2] &&
            DocumentCommands.Convert(b,BlockTypes.Quote).Id==b.Id,"section reordering and stable conversion");
        w.ManualOrder([pdf.Id,old.Id]);
        Assert(w.List().Single(x=>x.Id==old.Id).Ordering==2,"manual page order");
    }
}
