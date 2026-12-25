using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record SpaceInfo(string Id,string Name);
public sealed record PageDesign(Guid? Base=null,string Font="",int Size=16,int Width=810,bool Rtl=false,
    string Alphabet="",bool Track=false,string Script="",string Header="",string Footer="",string PaperSize="A4");
public sealed record Layout(Guid[] Tabs,Guid? Active,double Width,bool Collapsed,bool Inspector,bool Focus,Guid[] Folded);
public sealed record Annotation(Guid Id,Guid? Block,string Quote,string Note,bool Resolved);
public sealed record DocumentVersion(DateTime Recorded,Page Snapshot);

public sealed partial class Workspace
{
    public string Space {get;private set;}="main";
    public List<SpaceInfo> Worlds()
    {
        using var cmd=Command("SELECT id,name FROM worlds ORDER BY rowid");
        using var reader=cmd.ExecuteReader();
        var worlds=new List<SpaceInfo>();
        while(reader.Read()) worlds.Add(new(reader.GetString(0),reader.GetString(1)));
        return worlds;
    }
    public string CreateWorld(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var id=Guid.NewGuid().ToString();
        using var cmd=Command("INSERT INTO worlds VALUES($id,$name)",("$id",id),("$name",name.Trim()));
        cmd.ExecuteNonQuery();
        return id;
    }
    public void SwitchWorld(string id)
    {
        using var cmd=Command("UPDATE workspace SET active_world=$id WHERE EXISTS(SELECT 1 FROM worlds WHERE id=$id)",("$id",id));
        if(cmd.ExecuteNonQuery()!=1) throw new InvalidDataException();
        Space=id;
    }
    private void ValidateScope(Page page,string space,SqliteTransaction tx)
    {
        if (page.Info.Design is { } design)
        {
            if (design.Size is <10 or >48 || design.Width is <400 or >1800) throw new InvalidDataException("Invalid page layout");
            var seen=new HashSet<Guid>{page.Id};
            for(var id=design.Base;id.HasValue;id=ReadDetails(id.Value,tx)?.Design?.Base)
                if (!seen.Add(id.Value)) throw new InvalidDataException("Circular inheritance");
        }
        var deps=WorldIndex.Dependencies(new Entry(page.Id,page.Title,page.Info,page.Parent)).ToHashSet();
        deps.UnionWith(page.Blocks.SelectMany(b=>b.References).Select(x=>x.Target));
        deps.UnionWith(page.Blocks.SelectMany(b=>b.Layout?.Canvas?.Cards??[]).Where(c=>c.Page!=null).Select(c=>c.Page!.Value));
        if(page.Parent.HasValue) deps.Add(page.Parent.Value);
        foreach(var dep in deps)
        {
            using var cmd=Command("SELECT space FROM pages WHERE id=$id",("$id",dep.ToString()));
            cmd.Transaction=tx;
            var owner=cmd.ExecuteScalar() as string;
            if(owner!=null && owner!=space) throw new InvalidDataException("Cross-world reference");
            if(owner==null && page.Info.Facts.Any(f=>f.Binding?.Pages?.Contains(dep)==true) && dep!=page.Id)
                throw new InvalidDataException("Missing property target");
        }
    }

    public void SaveLayout(string name,Layout layout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var cmd=Command("INSERT INTO layouts VALUES($w,$name,$data) ON CONFLICT(space,name) DO UPDATE SET data=$data",
            ("$w",Space),("$name",name.Trim()),("$data",JsonSerializer.Serialize(layout)));
        cmd.ExecuteNonQuery();
    }
    public Dictionary<string,Layout> Layouts()
    {
        using var cmd=Command("SELECT name,data FROM layouts WHERE space=$w ORDER BY name",("$w",Space));
        using var rows=cmd.ExecuteReader();
        var result=new Dictionary<string,Layout>();
        while(rows.Read()) result.Add(rows.GetString(0),JsonSerializer.Deserialize<Layout>(rows.GetString(1))!);
        return result;
    }

    private void TrackPrevious(Page page,string space,SqliteTransaction tx)
    {
        if (page.Revision==0) return;
        if (page.Info.Design?.Track!=true && ReadDetails(page.Id,tx)?.Design?.Track!=true) return;
        var prior=ReadPage(page.Id,space,tx);
        using var cmd=Command("INSERT INTO revisions VALUES($p,$r,$when,$data)",("$p",page.Id.ToString()),
            ("$r",prior.Revision),("$when",DateTime.UtcNow.ToString("O")),("$data",JsonSerializer.Serialize(prior)));
        cmd.Transaction=tx;
        cmd.ExecuteNonQuery();
    }

    public List<DocumentVersion> Documents(Guid page)
    {
        using var cmd=Command("SELECT recorded,snapshot FROM revisions JOIN pages p ON p.id=page WHERE page=$p AND space=$w ORDER BY revisions.revision DESC",
            ("$p",page.ToString()),("$w",Space));
        using var rows=cmd.ExecuteReader();
        var result=new List<DocumentVersion>();
        while(rows.Read()) result.Add(new(rows.GetDateTime(0),JsonSerializer.Deserialize<Page>(rows.GetString(1))!));
        return result;
    }

    public void Comment(Guid page,Guid? block,string quote,string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var current=Load(page);
        if (block!=null && !current.Blocks.Any(x=>x.Id==block && x.Text.Contains(quote,StringComparison.Ordinal)))
            throw new InvalidOperationException("Annotation target changed");
        using var cmd=Command("INSERT INTO annotations VALUES($id,$p,$b,$q,$n,$t,0)",("$id",Guid.NewGuid().ToString()),
            ("$p",page.ToString()),("$b",(object?)block?.ToString()??DBNull.Value),("$q",quote),("$n",text),("$t",DateTime.UtcNow.ToString("O")));
        cmd.ExecuteNonQuery();
    }

    public List<Annotation> Notes(Guid page)
    {
        using var cmd=Command("SELECT a.id,block,quote,note,resolved FROM annotations a JOIN pages p ON p.id=a.page WHERE a.page=$p AND p.space=$w ORDER BY recorded",
            ("$p",page.ToString()),("$w",Space));
        using var rows=cmd.ExecuteReader();
        var results=new List<Annotation>();
        while(rows.Read()) results.Add(new(Guid.Parse(rows.GetString(0)),rows.IsDBNull(1)?null:Guid.Parse(rows.GetString(1)),rows.GetString(2),rows.GetString(3),rows.GetBoolean(4)));
        return results;
    }

    public void ResolveNote(Guid id,bool done)
    {
        using var cmd=Command("UPDATE annotations SET resolved=$d WHERE id=$id AND page IN (SELECT id FROM pages WHERE space=$w)",
            ("$id",id.ToString()),("$d",done),("$w",Space));
        cmd.ExecuteNonQuery();
    }
}
