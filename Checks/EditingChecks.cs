using Atrament.Core;

internal static class EditingChecks
{
    public static void Run(string folder)
    {
        string file=Path.Combine(folder,"editor.atrament");
        Guid origin,linked;
        using(var w=Workspace.Create(file,"Editing"))
        {
            var first=Block.New().Edit("Ada Ada").Toggle(0,7,StyleFlags.Bold);
            var p=w.Save(Page.New() with {Blocks=[first]});
            var (source,target)=w.LinkSelection(p,0,4,7,null,"Person");
            origin=p.Id;linked=target.Id;
            Assert(source.Blocks.Single().References.SequenceEqual([new TextLink(4,3,target.Id)]) &&
                target.Blocks.Single().Text=="" && target.Info.Kind=="Person" && !w.Connections(origin).Any(),
                "only selected occurrence is linked and no typed relationship is invented");
            try {w.LinkSelection(p,0,0,3,null);throw new Exception("stale revision accepted");}
            catch(InvalidOperationException) {}
            Assert(w.List().Count==2,"stale link creation rolls back empty page");
            var split=source.Split(0,3,4);
            Assert(split.Blocks[1].Text=="Ada" && split.Blocks[0].Text=="Ada" &&
                split.Blocks[1].References.Single().Start==0 && split.Blocks[1].Spans.Single().Length==3,
                "paragraph split retains formatting, offsets and target");
            var join=split.Join(0);
            Assert(join.Blocks[0].References.Single().Start==3 && join.Blocks[0].Text=="AdaAda","join restores linked ranges");
            var changed=first.Mark(4,7,target.Id).Edit("Yo Ada Ada");
            Assert(changed.References.Single().Start==7 && changed.Edit("Yo Ada ").References.Count==0,"range shifts and removal");
            var typed=w.LinkSelection(source,0,0,3,target.Id);
            Assert(w.List().Count==2 && w.TextReferences(origin).Count==2,"existing target reused on explicit second link");
            w.Save(typed.Source with {Blocks=[typed.Source.Blocks[0].Mark(0,3,null)]});
            w.Save(target with {Title="Ada II"});
        }
        using var reopened=Workspace.Open(file);
        Assert(reopened.TextReferences(origin).Single().Title=="Ada II" && reopened.TextReferences(linked).Single().Incoming &&
            reopened.References()[origin].Contains(linked) && reopened.List(View.Linked).Count==2,
            "durable inline link, backlink, rename and deletion warning");
    }

    private static void Assert(bool ok,string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }
}
