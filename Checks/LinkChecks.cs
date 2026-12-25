using Atrament.Core;

internal static class LinkChecks
{
    public static void Run(string root)
    {
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception(label);
            Console.WriteLine("PASS wiki "+label);
        }
        var path=Path.Combine(root,"links.atrament");
        using var work=Workspace.Create(path,"Test");
        var h=Block.New(BlockTypes.Heading).Edit("Kale");
        var section=Block.New(BlockTypes.Heading).Edit("Kapı") with {Layout=new(Level:2)};
        var target=work.Save(Page.New() with {Title="Ada",Blocks=[h,section,Block.New().Edit("Sahil")]});
        var folder=work.Save(Page.New() with {Title="Kuzey",Folder=true});
        var twin=work.Save(Page.New() with {Title="Ada",Parent=folder.Id});
        var note=work.Save(Page.New() with {Title="Defter"});
        work.Save(Page.New() with {Title="Silindi",Trashed=true});
        var notes=work.NoteIndex();
        Check(notes.Find(note.Id,"Ada").Count(x=>x.Exact)==2 && notes.Find(note.Id,"Kuzey/Ada.md").Single(x=>x.Exact).Target.Page==twin.Id,"duplicate titles disambiguated by path");
        Check(notes.Find(target.Id,"#Kapı").Single().Target.Block==section.Id &&
            notes.Find(note.Id,"Ada#Kale#Kapı|Geçit").Single(x=>x.Exact).Target.Block==section.Id,"local and nested headings");
        Check(notes.Find(note.Id,"##Kapı").Single().Target.Block==section.Id &&
            notes.Find(note.Id,"^^Sahil").Single().Target.Block==target.Blocks[^1].Id,"workspace heading and paragraph search");
        var pasted=notes.ResolveMarkup(note.Id,Block.New().Edit("Bak [[Ada]] [[Ada#Kapı|Geçit]] [Not](Kuzey/Ada.md) [[Eksik]]"));
        Check(pasted.Text=="Bak [[Ada]] Geçit Not [[Eksik]]" && pasted.References.Count==2 &&
            pasted.References[0].Destination==section.Id && pasted.References[1].Target==twin.Id,"explicit wiki and relative Markdown paste, ambiguous targets untouched");
        var b=Block.New().Edit("Bir kule var").Toggle(4,8,StyleFlags.Bold);
        b=NoteLinks.Insert(b,4,8,new(target.Id,section.Id),"kule");
        note=work.Save(note with {Blocks=[b]});
        Check(b.Spans.Single().Length==4 && b.References.Single().Destination==section.Id,"retain selected formatting and block identifier");
        var first=NoteLinks.Insert(target.Blocks[^1],0,0,new(target.Id,h.Id),"Kale ");
        first=NoteLinks.Insert(first,0,0,new(twin.Id,Guid.Empty),"Öteki ");
        target=work.Save(target with {Title="Ada 2",Blocks=[h,section.Edit("Surlar"),first]});
        Check(work.TextReferences(target.Id).Count(x=>x.Other==target.Id)==2 && work.ResolveBlock(new(target.Id,section.Id))!.Value.Block.Text=="Surlar","same-page backlink and renamed heading target");
        var index=work.NoteIndex(includeText:false,includeLinks:true);
        var map=index.Map(true,false);
        Check(map.Nodes.Length==5 && map.Edges.Contains(new(h.Id,section.Id,true)) && map.Edges.Contains(new(note.Id,section.Id)) &&
            map.Edges.Contains(new(section.Id,twin.Id)),"only live pages and explicit links with section anchors");
        Check(map.Filter(note.Id,1,true).Nodes.Length==4 && map.Filter(note.Id,2,true).Nodes.Length==5 &&
            index.Map(false,false).Nodes.Length==3,"local depth uses pages independently of heading expansion");
        var properties=new WorldIndex([
            new Entry(note.Id,note.Title,Details.Empty with {Categories="Kıyı",Facts=[
                new(Guid.NewGuid(),"Örnek","",FieldType.Reference,twin.Id,Binding:new(Direction:Direction.Undirected)),
                new(Guid.NewGuid(),"Seçim","",FieldType.Pages,Binding:new(Pages:[target.Id]))]},null),
            new Entry(twin.Id,twin.Title,Details.Empty,null),new Entry(target.Id,target.Title,Details.Empty,null)]);
        var extended=map.WithReferences(properties,null).WithTags(properties);
        Check(extended.Nodes.Single(n=>n.Kind=="tag").Title=="#Kıyı" &&
            extended.Edges.Contains(new(note.Id,twin.Id,Undirected:true)) && extended.Edges.Contains(new(note.Id,target.Id)),
            "explicit tags, neutral relationships and page properties remain distinct");
        var saved=work.CreateLinkedNote(note,0,0,0,"Yeni","Git ");
        Check(work.Load(saved.Blocks[0].References[0].Target).Title=="Yeni","new page and inline link saved together");
        try{work.CreateLinkedNote(note,0,0,0,"Eski","Git ");throw new Exception("expected stale write rejection");}
        catch(InvalidOperationException){Check(!work.List().Any(x=>x.Title=="Eski"),"no orphan created after revision conflict");}
    }
}

