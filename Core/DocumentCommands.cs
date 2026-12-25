namespace Atrament.Core;

public enum LeaveBehind { Nothing,Link,Live }
public sealed record Target(Guid Page,Guid Block,string Locator="");
public sealed record PdfMark(Guid Id,Guid Block,int Number,string Kind,double X,double Y,double Width,double Height,string Note,string Quote);

public sealed partial class Workspace
{
    public Page Protect(Page page,bool locked)
    {
        using var cmd=Command("UPDATE pages SET locked=$flag,revision=revision+1 WHERE id=$id AND space=$w AND revision=$r AND trashed=0",
            ("$flag",locked),("$id",page.Id.ToString()),("$w",Space),("$r",page.Revision));
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("Page revision conflict");
        return Load(page.Id);
    }

    public void ManualOrder(IReadOnlyList<Guid> ids)
    {
        using var tx=db.BeginTransaction();
        for(int i=0;i<ids.Count;i++)
        {
            using var cmd=Command("UPDATE pages SET ordering=$n WHERE id=$p AND space=$w",("$n",i+1),("$p",ids[i].ToString()),("$w",Space));
            cmd.Transaction=tx;
            if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException();
        }
        tx.Commit();
    }

    public (Page Page,Block Block)? ResolveBlock(Target target)
    {
        using var cmd=Command("SELECT b.page FROM blocks b JOIN pages p ON p.id=b.page WHERE b.id=$b AND p.space=$w AND NOT p.trashed",
            ("$b",target.Block.ToString()),("$w",Space));
        if(cmd.ExecuteScalar() is not string raw) return null;
        var page=Load(Guid.Parse(raw));
        var block=page.Blocks.Single(x=>x.Id==target.Block);
        return (page,block);
    }

    public (Page Source,Page Destination) Extract(Page source,int index,int count,Guid? destination,
        string title,bool move,LeaveBehind leave,int? start=null,int? end=null)
    {
        if(source.ReadOnly || destination==source.Id || count<=0 || index<0 || count>source.Blocks.Count-index ||
            start.HasValue!=end.HasValue || !Enum.IsDefined(leave))
            throw new InvalidOperationException("Invalid extraction");
        var target=destination.HasValue ? Load(destination.Value) : Page.New() with {Title=title.Trim()};
        if(target.ReadOnly || destination==null && target.Title=="") throw new InvalidOperationException("Invalid destination");
        var from=source.Blocks.ToList();
        var original=from.GetRange(index,count);
        if(original.Any(b=>b.Kind==BlockTypes.Reference) && leave==LeaveBehind.Live) throw new InvalidOperationException("Recursive reference");
        var extracted=original.ToArray();
        if(start is int lo && end is int hi)
        {
            if(count!=1 || lo<0 || hi>original[0].Text.Length || hi<=lo || original[0].Kind is BlockTypes.File or BlockTypes.Sheet or BlockTypes.Reference or BlockTypes.Query)
                throw new InvalidOperationException();
            var b=original[0];
            var snippet=Paragraphs.Slice(b,lo,hi) with {Id=Guid.NewGuid(),Kind=BlockTypes.Paragraph,Done=false};
            extracted=[snippet];
            if(leave==LeaveBehind.Link)
            {
                var marked=b.Mark(lo,hi,target.Id);
                from[index]=marked with {Links=marked.References.Select(l=>l.Start==lo ? l with {Destination=snippet.Id}:l).ToArray()};
            }
            else if(leave==LeaveBehind.Live)
            {
                from.RemoveAt(index);
                var pieces=new List<Block>();
                if(lo>0) pieces.Add(Paragraphs.Slice(b,0,lo));
                pieces.Add(DocumentCommands.Reference(target.Id,snippet.Id,snippet.Text,true) with {Id=lo==0 ? b.Id : Guid.NewGuid()});
                if(hi<b.Text.Length) pieces.Add(Paragraphs.Slice(b,hi,b.Text.Length) with {Id=Guid.NewGuid()});
                from.InsertRange(index,pieces);
            }
            else if(move) from[index]=b.Edit(b.Text.Remove(lo,hi-lo),lo);
        }
        else
        {
            if(!move) extracted=DocumentCommands.Clone(original);
            if(move) from.RemoveRange(index,count);
            if(leave!=LeaveBehind.Nothing)
            {
                var refs=extracted.Select(b=>DocumentCommands.Reference(target.Id,b.Id,
                    leave==LeaveBehind.Live && b.Text.Length>0 ? b.Text : target.Title,leave==LeaveBehind.Live));
                from.InsertRange(move?index:index+count,refs);
            }
        }
        if(from.Count==0) from.Add(Block.New());
        var into=target.Blocks.ToList();
        if(into.Count==1 && into[0].Kind==BlockTypes.Paragraph && into[0].Text=="" && destination==null) into.Clear();
        into.AddRange(extracted);
        using var tx=db.BeginTransaction();
        if(destination==null) target=WritePage(target,null,tx);
        if(move || leave!=LeaveBehind.Nothing)
            source=WritePage(source with {Blocks=from},null,tx);
        target=WritePage(target with {Blocks=into},null,tx);
        if(move && start==null)
        {
            foreach(var b in extracted)
            {
                using var cmd=Command("""
                    UPDATE text_links SET target=$to WHERE destination=$block;
                    UPDATE annotations SET page=$to WHERE page=$from AND block=$block;
                    UPDATE pins SET page=$to WHERE page=$from AND block=$block;
                    """,("$block",b.Id.ToString()),("$to",target.Id.ToString()),("$from",source.Id.ToString()));
                cmd.Transaction=tx;
                cmd.ExecuteNonQuery();
            }
        }
        tx.Commit();
        return (Load(source.Id),Load(target.Id));
    }

    public void AddMark(PdfMark m)
    {
        if(m.Kind is not ("highlight" or "underline" or "comment") || m.Number<=0 ||
           m.X<0 || m.Y<0 || m.Width<=0 || m.Height<=0 || m.X+m.Width>1.00001 || m.Y+m.Height>1.00001)
            throw new InvalidDataException();
        using var cmd=Command("""
            INSERT INTO pdf_marks SELECT $i,$b,$n,$k,$x,$y,$w,$h,$note,$q WHERE EXISTS
            (SELECT 1 FROM blocks b JOIN pages p ON b.page=p.id WHERE b.id=$b AND p.space=$s AND NOT p.trashed AND NOT p.locked AND b.kind='file')
            """,("$i",m.Id.ToString()),("$b",m.Block.ToString()),("$n",m.Number),("$k",m.Kind),("$x",m.X),
            ("$y",m.Y),("$w",m.Width),("$h",m.Height),("$note",m.Note),("$q",m.Quote),("$s",Space));
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidOperationException("Read-only or missing PDF");
    }
    public List<PdfMark> Marks(Guid block,int number)
    {
        using var cmd=Command("SELECT id,kind,x,y,width,height,note,quote FROM pdf_marks WHERE block=$b AND number=$n",("$b",block.ToString()),("$n",number));
        using var r=cmd.ExecuteReader();
        var list=new List<PdfMark>();
        while(r.Read()) list.Add(new(Guid.Parse(r.GetString(0)),block,number,r.GetString(1),r.GetDouble(2),r.GetDouble(3),r.GetDouble(4),r.GetDouble(5),r.GetString(6),r.GetString(7)));
        return list;
    }
}

public static class DocumentCommands
{
    public static Block Reference(Guid page,Guid block,string caption,bool live,string locator="")
    {
        var label=string.IsNullOrWhiteSpace(caption) ? "↗" : caption;
        if(label.Length>120) label=label[..(char.IsHighSurrogate(label[118])?118:119)]+"…";
        return new(Guid.NewGuid(),live?BlockTypes.Reference:BlockTypes.Paragraph,label,Links:[new TextLink(0,label.Length,page,block,locator)]);
    }

    public static Block[] Clone(IEnumerable<Block> original)
    {
        var blocks=original.ToArray();
        var map=blocks.ToDictionary(x=>x.Id,_=>Guid.NewGuid());
        return blocks.Select(b=>
        {
            var text=b.Text;
            if(b.Kind==BlockTypes.Sheet)
                foreach(var pair in map) text=text.Replace($"[{pair.Key}]",$"[{pair.Value}]");
            return b with {Id=map[b.Id],Text=text};
        }).ToArray();
    }

    public static Page MoveSection(Page page,int heading,int destination)
    {
        var blocks=page.Blocks.ToList();
        if(heading==destination || blocks[heading].Kind!=BlockTypes.Heading ||
            destination!=blocks.Count && blocks[destination].Kind!=BlockTypes.Heading) return page;
        var end=blocks.FindIndex(heading+1,b=>b.Kind==BlockTypes.Heading && (b.Layout?.Level??1)<=(blocks[heading].Layout?.Level??1));
        if(end<0) end=blocks.Count;
        if(destination>heading&&destination<end)return page;
        var section=blocks.GetRange(heading,end-heading);
        blocks.RemoveRange(heading,section.Count);
        blocks.InsertRange(destination>heading?destination-section.Count:destination,section);
        return page with {Blocks=blocks};
    }

    public static bool Convertible(Block b)=>b.Kind is BlockTypes.Paragraph or BlockTypes.Heading or BlockTypes.Quote or BlockTypes.Task;
    public static Block Convert(Block b,string kind)
    {
        if(!Convertible(b) || !Convertible(Block.New(kind))) throw new InvalidOperationException();
        return b with {Kind=kind,Done=kind==BlockTypes.Task && b.Done,
            MarkdownSource=null,Layout=b.Layout is {} l ? l with {Marker="",Fence=null}:null};
    }
}
