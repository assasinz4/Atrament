using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atrament.Core;

public sealed record Binding(Guid? From=null,Guid? To=null,Guid? ComputedFrom=null,bool Age=false,
    GeometryData? Geometry=null,string Usage="",int? Reveal=null,
    Direction Direction=Direction.Forward, string Attributes="",bool HistoricalName=false,
    string Aggregate="",string Measure="",string Via="",Guid[]? Pages=null,bool Unset=false);
public enum Direction { Forward,Reverse,Undirected }

public sealed record GeometryData(Guid Image,string Shape,string Layer,string Coordinates,string Color)
{
    public IEnumerable<(double X,double Y)> Points()
    {
        foreach (var pair in Coordinates.Split(';',StringSplitOptions.RemoveEmptyEntries))
        {
            var xy=pair.Split(',');
            if (xy.Length!=2 || !int.TryParse(xy[0],out int x) || !int.TryParse(xy[1],out int y) ||
                x is <0 or >10000 || y is <0 or >10000) throw new InvalidDataException("Invalid map coordinates");
            yield return (x/10000d,y/10000d);
        }
    }
}

public sealed partial class Workspace
{
    public WorldIndex Index(Guid? scenario=null)
    {
        var entries=new List<Entry>();
        var changes=scenario is Guid id ? Changes(id).ToDictionary(x=>x.Page,x=>x.Proposed) : [];
        foreach (var p in List())
            entries.Add(new(p.Id,p.Title,changes.GetValueOrDefault(p.Id)??ReadDetails(p.Id)??Details.Empty,p.Parent));
        return new(entries);
    }

    public string Preview(Guid id)
    {
        using var cmd=Command("SELECT substr(content,1,200) FROM blocks WHERE page=$p AND kind IN ('paragraph','quote','markdown','heading') AND content<>'' ORDER BY position LIMIT 1",
            ("$p",id.ToString()));
        return cmd.ExecuteScalar() as string ?? "";
    }

    public Page SaveTemplate(Guid source,string title)=>Instantiate(source,title,null,true,true);
    public Page Instantiate(Guid template,string name,ISet<Guid>? retain=null,bool references=false,bool saveTemplate=false)
    {
        var origin=Load(template);
        if (origin.Trashed || string.IsNullOrWhiteSpace(name)) throw new InvalidDataException();
        var fresh=Page.New() with { Title=name.Trim() };
        var ids=origin.Blocks.ToDictionary(b=>b.Id,_=>Guid.NewGuid());
        Guid? Remap(Guid? id)=>id==origin.Id?fresh.Id:id;
        Block Copy(Block b)
        {
            var text=b.Text;
            if(b.Kind==BlockTypes.Sheet)
            {
                foreach(var pair in ids)text=text.Replace($"[{pair.Key}]",$"[{pair.Value}]");
                if(!references)text=Regex.Replace(text,@"\[([0-9a-fA-F-]{36})\]",m=>
                    Guid.TryParse(m.Groups[1].Value,out var key) && ids.ContainsValue(key)?m.Value:"#REF!");
            }
            var links=references?b.Links?.Select(l=>l with {Target=Remap(l.Target)!.Value,
                Destination=l.Destination is Guid target && ids.TryGetValue(target,out var dest)?dest:l.Destination}).ToArray():null;
            return b with {Id=ids[b.Id],Text=text,Kind=!references && b.Kind==BlockTypes.Reference?BlockTypes.Paragraph:b.Kind,
                Links=links,Urls=references?b.Urls:null};
        }
        Fact CopyFact(Fact f)
        {
            var binding=f.Binding;
            var keep=retain==null || retain.Contains(f.Id);
            if(!keep || !references && (f.Type==FieldType.Pages || binding?.ComputedFrom!=null))
                return new(Guid.NewGuid(),f.Name,"",f.Type,Binding:new(Unset:true));
            if(binding!=null)binding=binding with {Pages=binding.Pages?.Select(i=>Remap(i)!.Value).ToArray(),
                ComputedFrom=Remap(binding.ComputedFrom),From=references?Remap(binding.From):null,To=references?Remap(binding.To):null,
                Geometry=binding.Geometry is { } g && ids.TryGetValue(g.Image,out var image)?g with {Image=image}:null};
            return f with {Id=Guid.NewGuid(),Target=Remap(f.Target),Binding=binding};
        }
        var meta=origin.Info.World;
        if(meta!=null || saveTemplate)
        {
            meta??=new();
            meta=meta with {Publish=false,Complete=false,Role=saveTemplate?Role.Template:meta.Role==Role.Template?Role.None:meta.Role,
                Date=!references && meta.Date is {Anchor:not null} or {Calendar:not null}?null:meta.Date};
        }
        var data=origin.Info with {Facts=origin.Info.Facts.Where(f=>f.Target==null || references && (retain==null || retain.Contains(f.Id)))
            .Select(CopyFact).ToArray(),World=meta,Design=origin.Info.Design is {} d && !references?d with {Base=null}:origin.Info.Design};
        return Save(fresh with {Blocks=origin.Blocks.Select(Copy).ToArray(),Data=data});
    }
}

public sealed partial class WorldIndex
{
    public static IEnumerable<string> Names(Entry e)=>e.Info.Aliases.Split([',',';','\n'],StringSplitOptions.TrimEntries)
        .Prepend(e.Title.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<IGrouping<string,Entry>> Duplicates()=>Entries.Values.SelectMany(e=>Names(e).Select(n=>(n,e)))
        .GroupBy(x=>x.n,x=>x.e,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1);

    public Dictionary<Guid,int> Affected(Guid root)
    {
        var reverse=Entries.Values.SelectMany(e=>Dependencies(e).Distinct().Select(d=>(d,e.Id))).ToLookup(x=>x.d,x=>x.Id);
        var depth=new Dictionary<Guid,int>{{root,0}};
        var pending=new Queue<Guid>();
        pending.Enqueue(root);
        while (pending.TryDequeue(out var id))
            foreach (var child in reverse[id])
                if (depth.TryAdd(child,depth[id]+1)) pending.Enqueue(child);
        depth.Remove(root);
        return depth;
    }

    public static IEnumerable<Guid> Dependencies(Entry e)
    {
        if (e.Info.Design?.Base is Guid basis) yield return basis;
        if (e.Meta.Date?.Anchor is Guid a) yield return a;
        if (e.Meta.Date?.Calendar is Guid c) yield return c;
        foreach (var f in e.Info.Facts)
        {
            foreach(var page in f.Binding?.Pages??[])yield return page;
            foreach (var id in new[]{f.Target,f.Binding?.ComputedFrom,f.Binding?.From,f.Binding?.To})
                if (id.HasValue) yield return id.Value;
        }
    }
}
