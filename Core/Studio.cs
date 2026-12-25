using System.Text.RegularExpressions;
namespace Atrament.Core;

public sealed record PenLine(string Color,double Thickness,double[] XY);
public sealed record Tile(Guid Id,double X,double Y,string Label,Guid? Page=null,Guid? Block=null,int Tint=0);
public sealed record Wire(Guid Start,Guid End);
public sealed record Drawing(Tile[] Cards,Wire[] Lines,PenLine[] Ink);
public sealed record Presentation(int Level=1,int Align=0,int Indent=0,int After=0,int Leading=130,
    int Width=0,string Caption="",string Note="",string Citation="",Drawing? Canvas=null,
    string Marker="",string? Fence=null)
{
    public void Validate()
    {
        if(Level is <1 or >6 || Align is <0 or >3 || Indent is <0 or >240 || After is <0 or >120 ||
            Leading is <100 or >300 || Width is <0 or >2400) throw new InvalidDataException("Layout");
        if(Canvas is not {} d)return;
        var ids=d.Cards.Select(c=>c.Id).ToHashSet();
        if(ids.Count!=d.Cards.Length || d.Cards.Any(c=>!double.IsFinite(c.X+c.Y)) ||
            d.Lines.Any(l=>!ids.Contains(l.Start)||!ids.Contains(l.End)) ||
            d.Ink.Any(i=>i.XY.Length%2!=0 || i.XY.Any(x=>!double.IsFinite(x)) || i.Thickness is <1 or >50 ||
            !Regex.IsMatch(i.Color,"^#[0-9a-fA-F]{6}$")))throw new InvalidDataException("Canvas");
    }
}
public sealed record Pin(Guid Id,string Name,Guid? Page,Guid? Block,string? Search,DateTime? Due,View View);

public sealed partial class Workspace
{
    public void Pin(Pin p)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(p.Name);
        if(p.Page is Guid id)
        {
            var owner=Load(id);
            if(p.Block!=null && !owner.Blocks.Any(x=>x.Id==p.Block))throw new InvalidDataException();
        }
        else if(p.Search==null||p.Block!=null||p.Due!=null)throw new InvalidDataException();
        using var c=Command("INSERT INTO pins VALUES($i,$s,$n,$p,$b,$q,$d,$v)",
            ("$i",p.Id.ToString()),("$s",Space),("$n",p.Name),("$p",(object?)p.Page?.ToString()??DBNull.Value),
            ("$b",(object?)p.Block?.ToString()??DBNull.Value),("$q",(object?)p.Search??DBNull.Value),
            ("$d",(object?)p.Due?.ToUniversalTime().Ticks??DBNull.Value),("$v",(int)p.View));
        c.ExecuteNonQuery();
    }
    public void Unpin(Guid id)
    {
        using var c=Command("DELETE FROM pins WHERE space=$s AND id=$id",("$s",Space),("$id",id.ToString()));
        c.ExecuteNonQuery();
    }
    public List<Pin> Pins(DateTime? due=null)
    {
        using var c=Command("""
          SELECT id,name,page,block,search,due,view FROM pins
          WHERE space=$s AND ($time IS NULL OR due<=$time)
          AND (page IS NULL OR EXISTS(SELECT 1 FROM pages p WHERE p.id=pins.page AND p.space=$s AND p.trashed=0))
          ORDER BY due,name
          """,("$s",Space),("$time",(object?)due?.ToUniversalTime().Ticks??DBNull.Value));
        using var r=c.ExecuteReader();var items=new List<Pin>();
        while(r.Read())items.Add(new(r.GetGuid(0),r.GetString(1),r.IsDBNull(2)?null:r.GetGuid(2),
            r.IsDBNull(3)?null:r.GetGuid(3),r.IsDBNull(4)?null:r.GetString(4),
            r.IsDBNull(5)?null:new DateTime(r.GetInt64(5),DateTimeKind.Utc).ToLocalTime(),(View)r.GetInt32(6)));
        return items;
    }
    public Page EditLive(Target target,long revision,string text)
    {
        var (owner,b)=ResolveBlock(target)??throw new InvalidOperationException("Missing source");
        if(owner.ReadOnly || owner.Revision!=revision || !DocumentCommands.Convertible(b))
            throw new InvalidOperationException("Source changed or locked");
        return Save(owner with {Blocks=owner.Blocks.Select(x=>x.Id==b.Id?x.Edit(text):x).ToArray()});
    }
}
public static class SearchTerms
{
    private static readonly Regex Token=new(@"(?i)(?:^|\s)(-?)(?:(file|title|path|tag|type|canon|has|text|property):)?(""[^""]*""|\S+)",RegexOptions.NonBacktracking);
    public static bool Advanced(string q)=>q.Contains('"')||Token.Matches(q).Any(x=>x.Groups[1].Length+x.Groups[2].Length>0);
    public static string Needle(string q)=>!Advanced(q)?q.Trim():Token.Matches(q)
        .FirstOrDefault(x=>x.Groups[1].Length==0 && x.Groups[2].Value.ToLowerInvariant() is "" or "text")?.Groups[3].Value.Trim('"')??"";
    public static List<PageInfo> Filter(Workspace work,View view,string query)
    {
        var terms=Token.Matches(query).Select(x=>(neg:x.Groups[1].Length>0,key:x.Groups[2].Value.ToLowerInvariant(),value:x.Groups[3].Value.Trim('"'))).ToArray();
        var all=work.List().ToDictionary(x=>x.Id);
        string PathOf(PageInfo item)
        {
            var seen=new HashSet<Guid>();var path=item.Title;
            while(item.Parent is Guid id && seen.Add(id) && all.TryGetValue(id,out var parent))
            {path=parent.Title+"/"+path;item=parent;}
            return path;
        }
        return work.List(view).Where(item=>{
            var p=work.Load(item.Id);var info=p.Info;
            return terms.All(t=>{
                bool Has(string s)=>s.Contains(t.value,StringComparison.CurrentCultureIgnoreCase);
                bool Body()=>p.Blocks.Any(b=>b.Kind!=BlockTypes.Query && (Has(b.Text) || (b.Asset!=null && work.ReadAssetText(b.Asset) is string at && Has(at))));
                bool Property()=>info.Facts.Any(f=>Has(f.Name)||Has(f.Value)||Has(f.Source));
                return t.neg!=(t.key switch {
                    "title" or "file"=>Has(p.Title),"path"=>Has(PathOf(item)),"tag"=>Has(info.Categories),
                    "canon"=>Has(info.Canon),"type"=>Has(info.Kind),"text"=>Body(),"property"=>Property(),
                    "has"=>p.Blocks.Any(b=>b.Kind.Equals(t.value,StringComparison.OrdinalIgnoreCase) ||
                        t.value=="link" && b.References.Count>0 || t.value=="canvas" && b.Layout?.Canvas!=null),
                    _=>Has(p.Title)||Has(info.Aliases)||Has(info.Kind)||Has(info.Categories)||Has(info.Canon)||Property()||Body()
                });
            });
        }).ToList();
    }
}
public sealed record TextRange(int First,int Start,int Last,int End)
{
    public Block[] Slice(Page p)=>p.Blocks.Skip(First).Take(Last-First+1).Select((b,i)=>
        Paragraphs.Slice(b,i==0?Start:0,i+First==Last?End:b.Text.Length)).ToArray();
    public Page Replace(Page p,string value)
    {
        var blocks=p.Blocks.ToList();
        if(p.ReadOnly || blocks.GetRange(First,Last-First+1).Any(b=>!DocumentCommands.Convertible(b)))
            throw new InvalidOperationException("Selection includes non-text content");
        var left=Paragraphs.Slice(blocks[First],0,Start);
        var right=Paragraphs.Slice(blocks[Last],End,blocks[Last].Text.Length);
        var lines=value.ReplaceLineEndings("\n").Split('\n');
        var add=lines.Select((line,i)=>i==0?left.Edit(left.Text+line):Block.New() with {Text=line}).ToList();
        add[^1]=Paragraphs.Concat(add[^1],right);
        blocks.RemoveRange(First,Last-First+1);blocks.InsertRange(First,add);
        return p with {Blocks=blocks};
    }
}
