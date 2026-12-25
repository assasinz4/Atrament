using Atrament.Core;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text;

internal static class ScopeChecks
{
    public static void Run(string folder)
    {
        var path=Path.Combine(folder,"scoped.atrament");
        using var w=Workspace.Create(path,"Book & notes");
        var design=new PageDesign(Alphabet:"ABCÖ",Track:true);
        var amount=new Fact(Guid.NewGuid(),"Quantity","12",FieldType.Integer);
        var intro=Block.New().Edit("Old abc Old").Toggle(4,7,StyleFlags.Bold);
        var other=Block.New(BlockTypes.Sheet) with {Text="=1+2"};
        var a=w.Save(Page.New() with {Title="Old A",Data=new Details("Custom","","","",[amount],Design:design),Blocks=[intro,other]});
        var b=w.Save(Page.New() with {Title="Old B",Data=Details.Empty with {Facts=[amount with {Id=Guid.NewGuid(),Value="9"}]}});
        var second=w.CreateWorld("II");
        var selected=new HashSet<Guid>{a.Id,b.Id};
        w.SaveLayout("desk",new([a.Id,b.Id],a.Id,280,false,true,false,[]));
        w.SwitchWorld(second);
        Check(w.List().Count==0 && w.Layouts().Count==0 && w.Sheets().Count==0 && w.LoadSheet(other.Id)==null,"empty isolated world");
        var c=w.Save(Page.New() with {Title="Old C"});
        Reject(()=>w.Load(a.Id));
        Reject(()=>w.Save(c with {Parent=a.Id}));
        Reject(()=>w.Save(c with {Data=Details.Empty with {Facts=[new Fact(Guid.NewGuid(),"custom","",FieldType.Reference,a.Id)]}}));
        Check(w.Load(c.Id).Revision==1,"no cross-world parent, fact or page reads");
        w.SwitchWorld("main");
        Check(w.Layouts()["desk"].Tabs.SequenceEqual([a.Id,b.Id]) && w.List().Count==2,"world layout restore");
        var plan=w.PreviewBatch(selected,p=>Batch.Replace(p,"Old","Newer"));
        Check(plan.Changes.Count==2 && w.Load(a.Id).Title=="Old A","batch preview does not write");
        var undo=w.CommitBatch(plan);
        var edited=w.Load(a.Id);
        Check(edited.Blocks[0].Text=="Newer abc Newer" && edited.Blocks[0].Spans.Single().Start==6 &&
            edited.Blocks[1].Text=="=1+2","literal replacement preserves formatting and formulas");
        Check(w.Documents(a.Id).Single().Snapshot.Title=="Old A","tracked before-image");
        w.CommitBatch(undo);
        Check(w.Load(b.Id).Title==b.Title && w.Load(a.Id).Blocks[0].Text==intro.Text,"atomic batch undo");
        var all=w.PreviewBatch(new HashSet<Guid>{a.Id,b.Id,c.Id},p=>Batch.Replace(p,"Old","Revised"),true);
        Check(all.Changes.Count==3,"workspace scope includes independent worlds only by request");
        w.Save(w.Load(b.Id) with {Title="changed"});
        Reject(()=>w.CommitBatch(all));
        Check(w.Load(a.Id).Title==a.Title,"stale batch rejected without partial save");
        var fields=w.PreviewBatch(selected,p=>Batch.Set(p,"Quantity","31"));
        var revert=w.CommitBatch(fields);
        Check(w.Load(b.Id).Info.Facts.Single().Value=="31","shared typed value");
        w.CommitBatch(revert);
        w.Comment(a.Id,intro.Id,"abc","Review");
        w.ResolveNote(w.Notes(a.Id).Single().Id,true);
        Check(w.Notes(a.Id).Single().Resolved,"quoted comment retains block identity");
        var epub=Path.Combine(folder,"book.epub");
        BookExport.Write(epub,[w.Load(a.Id),w.Load(b.Id)],"A < B","tr",true);
        using var zip=ZipFile.OpenRead(epub);
        var raw=File.ReadAllBytes(epub);
        Check(zip.Entries[0].FullName=="mimetype" && BitConverter.ToUInt16(raw,8)==0 &&
            Encoding.ASCII.GetString(raw,38,20)=="application/epub+zip","EPUB first stored mimetype");
        foreach(var entry in zip.Entries.Skip(1))
        {
            using var stream=entry.Open();
            var doc=XDocument.Load(stream);
            if (entry.Name=="content.opf")
                Check(doc.Descendants().Count(x=>x.Name.LocalName=="itemref")==2,"EPUB spine and well-formed XML");
        }
        ViewChecks(w,a,b);
    }

    private static void ViewChecks(Workspace w,Page a,Page b)
    {
        var link=new Fact(Guid.NewGuid(),"xyz","",FieldType.Reference,b.Id,Since:1,Until:3);
        var name=new Fact(Guid.NewGuid(),"alias","Earlier",Since:1,Until:2,Binding:new(HistoricalName:true));
        var hidden=new Fact(Guid.NewGuid(),"Secret","internal",Perspective:"observer");
        var calendar=new DateSpec(2,RepeatYears:3,RepeatCount:4);
        var change=w.Load(a.Id);
        w.Save(change with {Data=change.Info with {Facts=[..change.Info.Facts,link,name,hidden],World=new(Role.Event,calendar)}});
        var derived=w.Save(Page.New() with {Data=Details.Empty with {Design=new(Base:a.Id)}});
        var index=w.Index();
        var visible=index.Project(2,"public");
        Check(visible.Entries[a.Id].Title=="Earlier" && visible.Entries[a.Id].Info.Facts.All(f=>f.Name!="Secret") &&
            index.Project(3,null).Entries[a.Id].Title=="Old A","historical names and perspective filtering");
        Check(index.Occurrences(a.Id).Select(x=>(int)x.Year).SequenceEqual([2,5,8,11]) && index.Occurrences(a.Id,5).Count()==1,"bounded recurrence");
        Check(visible.Entries[derived.Id].Info.Kind=="Custom" && visible.Aggregate(derived.Id,"Quantity","SUM")==12 &&
            !visible.Edges().Any(e=>e.Origin==derived.Id),"inherit explicit defaults without inheriting relationships");
        Check(visible.Aggregate(a.Id,"Quantity","SUM","xyz")==9 && index.Project(4,null).Aggregate(a.Id,"Quantity","SUM","xyz")==null,
            "time-scoped aggregation follows selected edges");
        var reverse=link with {Id=Guid.NewGuid(),Binding=new(Direction:Direction.Reverse)};
        var current=w.Load(a.Id);
        w.Save(current with {Data=current.Info with {Facts=[..current.Info.Facts,reverse]}});
        var graph=w.Index();
        Check(graph.Tree(graph.Edges(2)).Count()==3 && graph.Edges(2).Count()==2 && graph.Edges(5).Count()==0,
            "explicit directed tree terminates cycles");
        Check(w.References()[a.Id].Contains(b.Id),"reference-aware trash coverage");
        var cycle=w.Load(a.Id);
        Reject(()=>w.Save(cycle with {Data=cycle.Info with {Design=new(Base:derived.Id)}}));
    }

    private static void Check(bool condition,string message)
    {
        if(!condition) throw new InvalidDataException(message);
        Console.WriteLine("PASS "+message);
    }
    private static void Reject(Action action)
    {
        try {action();}
        catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException){return;}
        throw new Exception("Expected rejection");
    }
}
