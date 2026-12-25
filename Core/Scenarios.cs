using System.Text.Json;

namespace Atrament.Core;

public sealed record Change(Guid Page,Details Baseline,Details Proposed);
public sealed record Scenario(Guid Id,string Name);

public sealed partial class Workspace
{
    public Scenario CreateScenario(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var scenario=new Scenario(Guid.NewGuid(),name.Trim());
        using var cmd=Command("INSERT INTO scenarios VALUES($id,$name,$created,$world)",("$world",Space),("$id",scenario.Id.ToString()),
            ("$name",scenario.Name),("$created",DateTime.UtcNow.ToString("O")));
        cmd.ExecuteNonQuery();
        return scenario;
    }

    public List<Scenario> Scenarios()
    {
        using var cmd=Command("SELECT id,name FROM scenarios WHERE space=$world ORDER BY name",("$world",Space));
        using var reader=cmd.ExecuteReader();
        var rows=new List<Scenario>();
        while (reader.Read()) rows.Add(new(Guid.Parse(reader.GetString(0)),reader.GetString(1)));
        return rows;
    }

    public List<Change> Changes(Guid scenario)
    {
        using var cmd=Command("SELECT page,baseline,proposed FROM overrides JOIN scenarios ON scenario=scenarios.id WHERE scenario=$s AND space=$world",("$world",Space),("$s",scenario.ToString()));
        using var reader=cmd.ExecuteReader();
        var rows=new List<Change>();
        while (reader.Read()) rows.Add(new(Guid.Parse(reader.GetString(0)),JsonSerializer.Deserialize<Details>(reader.GetString(1))!,
            JsonSerializer.Deserialize<Details>(reader.GetString(2))!));
        return rows;
    }

    public void Propose(Guid scenario,Guid page,Details data)
    {
        data.World?.Validate();
        if (data.Facts.Any(f=>!f.Valid)) throw new InvalidDataException();
        var current=Load(page);
        if (!Scenarios().Any(x=>x.Id==scenario)) throw new InvalidOperationException();
        using var cmd=Command("""
            INSERT INTO overrides VALUES($s,$p,$b,$d)
            ON CONFLICT(scenario,page) DO UPDATE SET proposed=$d
            """,("$s",scenario.ToString()),("$p",page.ToString()),("$b",JsonSerializer.Serialize(current.Info)),
            ("$d",JsonSerializer.Serialize(data)));
        cmd.ExecuteNonQuery();
    }

    public void MergeScenario(Guid scenario,ISet<Guid> selected)
    {
        var changes=Changes(scenario).Where(x=>selected.Contains(x.Page)).Select(x=>(Change:x,Page:Load(x.Page))).ToList();
        if (changes.Count!=selected.Count || changes.Any(x=>x.Page.Trashed || !x.Page.Info.Same(x.Change.Baseline)))
            throw new InvalidOperationException("Conflict · main data changed");
        using var tx=db.BeginTransaction();
        foreach (var (change,page) in changes)
        {
            WritePage(page with {Data=change.Proposed},null,tx);
            using var clear=Command("DELETE FROM overrides WHERE scenario=$s AND page=$p",("$s",scenario.ToString()),("$p",page.Id.ToString()));
            clear.Transaction=tx;
            clear.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public Guid ResolveId(Guid id)
    {
        var visited=new HashSet<Guid>();
        while (visited.Add(id))
        {
            using var cmd=Command("SELECT retained FROM redirects WHERE retired=$p",("$p",id.ToString()));
            if (cmd.ExecuteScalar() is not string next) return id;
            id=Guid.Parse(next);
        }
        throw new InvalidDataException("Circular redirect");
    }

    public void MergeEntries(Guid keep,Guid retire)
    {
        if (keep==retire || ResolveId(keep)!=keep || ResolveId(retire)!=retire) throw new InvalidOperationException();
        var target=Load(keep);
        var other=Load(retire);
        if (target.ReadOnly || other.ReadOnly) throw new InvalidOperationException();
        var blockMap=other.Blocks.ToDictionary(x=>x.Id,_=>Guid.NewGuid());
        var all=List().Concat(List(View.Trash)).ToList();
        if (Hierarchy.Descendants(all,retire).Contains(keep)) throw new InvalidOperationException("Move descendant first");
        Guid? Map(Guid? id)=>id==retire ? keep : id;
        Fact Redirect(Fact fact)=>fact with
        {
            Target=Map(fact.Target),Binding=fact.Binding is { } b ? b with
            { From=Map(b.From),To=Map(b.To),ComputedFrom=Map(b.ComputedFrom),Pages=b.Pages?.Select(i=>i==retire?keep:i).Distinct().ToArray() } : null
        };
        Page RedirectPage(Page page)
        {
            var info=page.Info;
            var world=info.World;
            var design=info.Design;
            if (design?.Base==retire) design=design with {Base=keep};
            if (world?.Date is { } date) world=world with { Date=date with { Anchor=Map(date.Anchor),Calendar=Map(date.Calendar) }};
            var redirected=page.Blocks.Select(b=>b.References.Any(link=>link.Target==retire)
                ? b with {Links=b.References.Select(link=>link.Target==retire ? link with {Target=keep,
                    Destination=link.Destination is Guid dest && blockMap.TryGetValue(dest,out var id)?id:link.Destination} : link).ToArray()}
                : b).ToArray();
            return page with {Parent=Map(page.Parent),Blocks=redirected,Data=info with { World=world,Design=design,Facts=info.Facts.Select(Redirect).ToArray() }};
        }
        var updated=all.Where(x=>x.Id!=keep && x.Id!=retire).Select(x=>Load(x.Id))
            .Select(p=>(Before:p,After:RedirectPage(p))).Where(x=>x.Before.Parent!=x.After.Parent || !x.Before.Info.Same(x.After.Info) ||
                !x.Before.Blocks.SequenceEqual(x.After.Blocks)).ToList();
        var blocks=other.Blocks.Select(b=>
        {
            string raw=b.Text;
            if (b.Kind==BlockTypes.Sheet)
                foreach(var pair in blockMap) raw=raw.Replace($"[{pair.Key}]",$"[{pair.Value}]");
            return b with { Id=blockMap[b.Id],Text=raw };
        });
        var additions=other.Info.Facts.Select(f=>f with {Id=Guid.NewGuid(),
            Binding=f.Binding?.Geometry is { } g && blockMap.TryGetValue(g.Image,out var image)
                ? f.Binding with {Geometry=g with { Image=image }} : f.Binding });
        var merged=RedirectPage(target with { Blocks=[..target.Blocks,..blocks],Data=target.Info with
        {
            Aliases=string.Join(", ",new[]{target.Info.Aliases,other.Title,other.Info.Aliases}.Where(x=>x.Length>0)),
            Facts=[..target.Info.Facts,..additions]
        }});
        using var tx=db.BeginTransaction();
        foreach (var item in updated) WritePage(item.After,null,tx);
        WritePage(merged,null,tx);
        WritePage(other with { Trashed=true },null,tx);
        using var redirect=Command("INSERT INTO redirects VALUES($old,$new)",("$old",retire.ToString()),("$new",keep.ToString()));
        redirect.Transaction=tx;
        redirect.ExecuteNonQuery();
        foreach(var (retired,retained) in blockMap)
        {
            using var alias=Command("INSERT INTO block_redirects VALUES($old,$new)",("$old",retired.ToString()),("$new",retained.ToString()));
            alias.Transaction=tx;
            alias.ExecuteNonQuery();
        }
        using (var moveApp = Command("INSERT OR IGNORE INTO app_data(owner,app,kind,schema_version,payload,updated) SELECT $keep,app,kind,schema_version,payload,updated FROM app_data WHERE owner=$retire",
            ("$keep", keep.ToString()), ("$retire", retire.ToString())))
        {
            moveApp.Transaction = tx;
            moveApp.ExecuteNonQuery();
        }
        using (var dropApp = Command("DELETE FROM app_data WHERE owner=$retire", ("$retire", retire.ToString())))
        {
            dropApp.Transaction = tx;
            dropApp.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
