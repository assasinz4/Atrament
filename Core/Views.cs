using System.Globalization;
using System.Numerics;

namespace Atrament.Core;

public record Edge(Guid Origin,Guid Destination,Fact Record);
public record TreeRow(Guid Id,int Depth,bool Repeated,string Label);
public sealed partial class WorldIndex
{
    public IEnumerable<Edge> Edges(long? at=null)
    {
        foreach(var entry in Entries.Values)
            foreach(var f in entry.Info.Facts.Where(f=>f.Target.HasValue && Active(f,at)))
            {
                var target=f.Target!.Value;
                if (!Entries.ContainsKey(target)) continue;
                yield return f.Binding?.Direction==Direction.Reverse ? new(target,entry.Id,f) : new(entry.Id,target,f);
            }
    }

    public IEnumerable<TreeRow> Tree(IEnumerable<Edge> source,bool reverse=false)
    {
        var edges=source.ToList();
        var directed=edges.Select(e=>reverse ? (From:e.Destination,To:e.Origin,e.Record.Name) : (From:e.Origin,To:e.Destination,e.Record.Name)).ToList();
        foreach(var e in edges.Where(e=>e.Record.Binding?.Direction==Direction.Undirected))
            directed.Add(reverse ? (e.Origin,e.Destination,e.Record.Name) : (e.Destination,e.Origin,e.Record.Name));
        var outgoing=directed.ToLookup(x=>x.From);
        var targets=directed.Select(x=>x.To).ToHashSet();
        var seen=new HashSet<Guid>();
        var stack=new Stack<TreeRow>();
        foreach (var id in directed.Select(x=>x.From).Distinct().OrderBy(id=>targets.Contains(id)))
        {
            if(seen.Contains(id)) continue;
            stack.Push(new(id,0,false,""));
            while(stack.TryPop(out var current))
            {
                var repeated=!seen.Add(current.Id);
                yield return current with {Repeated=repeated};
                if(repeated) continue;
                foreach(var child in outgoing[current.Id].Reverse())
                    stack.Push(new(child.To,current.Depth+1,false,child.Name));
            }
        }
    }

    public IEnumerable<Moment> Occurrences(Guid id,long? at=null)
    {
        if (Resolve(id) is not { } start || Entries[id].Meta.Date is not { } spec) yield break;
        for(int i=0;i<(spec.RepeatYears==0 ? 1 : spec.RepeatCount);i++)
        {
            var delta=(BigInteger)spec.RepeatYears*i;
            var item=start with {Year=start.Year+delta,LastYear=start.LastYear+delta};
            if (at==null || item.Includes(at.Value)) yield return item;
        }
    }

    public WorldIndex Project(long? at,string? perspective)
    {
        var projected=new List<Entry>();
        foreach(var e in Entries.Values)
        {
            var facts=new List<Fact>();
            var kind=e.Info.Kind;
            var seen=new HashSet<Guid>();
            Entry? cursor=e;
            while(cursor!=null && seen.Add(cursor.Id))
            {
                if (kind.Length==0) kind=cursor.Info.Kind;
                var keys=facts.Select(f=>f.Name).ToHashSet();
                var inherited=cursor.Id!=e.Id;
                foreach(var f in cursor.Info.Facts)
                {
                    if (inherited && (f.Target!=null || f.Binding?.Geometry!=null || f.Binding?.HistoricalName==true || keys.Contains(f.Name))) continue;
                    if (perspective!=null && f.Perspective.Length>0 && f.Perspective!=perspective) continue;
                    if (f.Binding?.Unset!=true && Active(f,at)) facts.Add(f);
                }
                cursor=cursor.Info.Design?.Base is Guid parent ? Entries.GetValueOrDefault(parent) : null;
            }
            var names=facts.Where(f=>f.Binding?.HistoricalName==true).Select(f=>f.Value).Distinct().ToList();
            projected.Add(e with { Title=at!=null && names.Count>0 ? string.Join(" / ",names) : e.Title,
                Info=e.Info with { Kind=kind,Facts=facts.ToArray() } });
        }
        return new(projected);
    }

    public decimal? Aggregate(Guid id,string key,string operation,string via="")
    {
        if (!Entries.TryGetValue(id,out var e)) return null;
        IEnumerable<Entry> scope=[e];
        if (via.Length>0)
        {
            var ids=new HashSet<Guid>();
            foreach(var edge in Edges().Where(x=>x.Record.Name==via))
            {
                if(edge.Origin==id) ids.Add(edge.Destination);
                if(edge.Destination==id && edge.Record.Binding?.Direction==Direction.Undirected) ids.Add(edge.Origin);
            }
            scope=ids.Select(i=>Entries[i]);
        }
        var facts=scope.SelectMany(x=>x.Info.Facts).Where(x=>x.Name==key && x.Binding?.Aggregate is null or "").ToList();
        if (operation=="COUNT") return facts.Count;
        var nums=facts.Where(x=>x.Binding?.Unset!=true).Where(x=>x.Type is FieldType.Decimal or FieldType.Integer)
            .Select(x=>decimal.Parse(x.Value,CultureInfo.InvariantCulture)).ToList();
        if (nums.Count==0) return null;
        try {return operation switch {"SUM"=>nums.Sum(),"MIN"=>nums.Min(),"MAX"=>nums.Max(),"AVERAGE"=>nums.Average(),_=>null};}
        catch(OverflowException){return null;}
    }

    public string DisplayValue(Entry entry,Fact fact,long? at,string unknown)
    {
        if(fact.Binding?.Unset==true)return unknown;
        if(fact.Type==FieldType.Pages)return string.Join(" · ",(fact.Binding?.Pages??[]).Select(id=>Entries.GetValueOrDefault(id)?.Title??unknown));
        if (fact.Binding is { Aggregate.Length:>0 } b)
            return Aggregate(entry.Id,b.Measure,b.Aggregate,b.Via)?.ToString(CultureInfo.CurrentCulture)??unknown;
        return fact.Target is Guid id ? Entries.GetValueOrDefault(id)?.Title??unknown : Value(fact,at)??unknown;
    }
}
