using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record TextLink(int Start,int Length,Guid Target,Guid? Destination=null,string Locator="")
{
    public int End=>Start+Length;
}

public sealed record TextReference(Guid Other,string Title,string Label,bool Incoming,bool Trashed,Guid Block,int Offset,string Context,string Locator);
public sealed record UrlSpan(int Start,int Length,string Url)
{
    public int End=>Start+Length;
    public static bool Safe(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme is "https" or "http" or "mailto";
}

public static class InlineLinks
{
    public static void Validate(Block b)
    {
        if(b.Urls?.Any(x=>x.Start<0 || x.Length<1 || x.Start>b.Text.Length-x.Length || !UrlSpan.Safe(x.Url))==true)
            throw new InvalidDataException("Invalid hyperlink");
        int last=0;
        foreach (var link in b.References)
        {
            if (link.Start<last || link.Length<=0 || link.Start>b.Text.Length-link.Length || link.Target==Guid.Empty ||
                b.Kind is BlockTypes.Sheet or BlockTypes.File)
                throw new InvalidDataException("Invalid text link");
            last=link.End;
        }
    }

    public static Block Mark(this Block block,int start,int end,Guid? target)
    {
        if (start<0 || end<=start || end>block.Text.Length) throw new ArgumentOutOfRangeException(nameof(start));
        var links=block.References.Where(x=>x.End<=start || x.Start>=end).ToList();
        if (target is Guid id) links.Add(new(start,end-start,id));
        return block with {Links=links.Count==0 ? null : links.OrderBy(x=>x.Start).ToArray()};
    }

    public static TextLink[]? Rebase(IReadOnlyList<TextLink> links,int start,int oldEnd,int delta)
    {
        if (links.Count==0) return null;
        var result=new List<TextLink>();
        foreach (var link in links)
        {
            if (link.End<=start) result.Add(link);
            else if (link.Start>=oldEnd) result.Add(link with {Start=link.Start+delta});
            else
            {
                // Never extend a link onto unrelated replacement text across a boundary.
                var left=link.Start<start ? link.Start : start==link.Start && oldEnd<=link.End ? start : oldEnd+delta;
                var right=link.End>oldEnd ? link.End+delta : link.End==oldEnd && start>=link.Start ? oldEnd+delta : start;
                if (right>left) result.Add(link with {Start=left,Length=right-left});
            }
        }
        return result.Count>0 ? result.ToArray() : null;
    }
}

public sealed partial class Workspace
{
    private Dictionary<Guid,List<TextLink>> ReadLinks(Guid page,SqliteTransaction? transaction)
    {
        using var cmd=Command("""
            SELECT block,start,length,target,destination,locator FROM text_links l JOIN blocks b ON b.id=l.block
            WHERE b.page=$p ORDER BY block,start
            """,("$p",page.ToString()));
        cmd.Transaction=transaction;
        using var rows=cmd.ExecuteReader();
        var links=new Dictionary<Guid,List<TextLink>>();
        while(rows.Read())
        {
            var block=Guid.Parse(rows.GetString(0));
            if (!links.TryGetValue(block,out var list)) links[block]=list=[];
            list.Add(new(rows.GetInt32(1),rows.GetInt32(2),Guid.Parse(rows.GetString(3)),rows.IsDBNull(4)?null:Guid.Parse(rows.GetString(4)),rows.GetString(5)));
        }
        return links;
    }

    public List<TextReference> TextReferences(Guid page)
    {
        using var cmd=Command("""
            SELECT p.id,p.title,b.content,l.start,l.length,l.target=$id,p.trashed,b.id,l.destination,l.locator,b.page=l.target
            FROM text_links l JOIN blocks b ON b.id=l.block
            JOIN pages p ON p.id=CASE WHEN l.target=$id THEN b.page ELSE l.target END
            WHERE p.space=$w AND (l.target=$id OR b.page=$id)
            ORDER BY p.title,b.position,l.start
            """,("$id",page.ToString()),("$w",Space));
        using var rows=cmd.ExecuteReader();
        var result=new List<TextReference>();
        while(rows.Read())
        {
            var text=rows.GetString(2);
            var start=rows.GetInt32(3);var length=rows.GetInt32(4);
            var incoming=rows.GetBoolean(5);
            var context=text[Math.Max(0,start-42)..Math.Min(text.Length,start+length+55)].ReplaceLineEndings(" ");
            result.Add(new(Guid.Parse(rows.GetString(0)),rows.GetString(1),text.Substring(start,length),
                incoming,rows.GetBoolean(6),incoming ? Guid.Parse(rows.GetString(7)) : rows.IsDBNull(8)?Guid.Empty:Guid.Parse(rows.GetString(8)),
                incoming?start:0,context,incoming?"":rows.GetString(9)));
            if(incoming && rows.GetBoolean(10))
                result.Add(result[^1] with {Incoming=false,Block=rows.IsDBNull(8)?Guid.Empty:Guid.Parse(rows.GetString(8)),Offset=0,Locator=rows.GetString(9)});
        }
        return result;
    }

    public (Page Source,Page Target) LinkSelection(Page source,int index,int start,int end,Guid? existing,string? kind=null)
    {
        var block=source.Blocks[index];
        var label=block.Text[start..end].Trim();
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if(source.Trashed || source.Id==existing || source.Revision<1) throw new InvalidOperationException();
        var target=existing is Guid id ? Load(id) : Page.New() with {Title=label};
        if (target.Trashed) throw new InvalidOperationException();
        var update=!string.IsNullOrWhiteSpace(kind) && target.Info.Kind!=kind.Trim();
        if (update) target=target with {Data=target.Info with {Kind=kind!.Trim()}};
        var blocks=source.Blocks.ToArray();
        blocks[index]=block.Mark(start,end,target.Id);
        BlockTypes.Validate(blocks[index]);
        using var tx=db.BeginTransaction();
        if (existing==null || update) target=WritePage(target,null,tx);
        var saved=WritePage(source with {Blocks=blocks},null,tx);
        tx.Commit();
        return (saved,target);
    }
}
