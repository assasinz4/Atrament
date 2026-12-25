namespace Atrament.Core;

public sealed record Finding(Guid Page,string Code,string Detail,bool Excepted);
public sealed partial class WorldIndex
{
    public IEnumerable<Finding> Check()
    {
        var rules=Entries.Values.Where(e=>e.Meta.Role==Role.Rule).ToList();
        foreach(var e in Entries.Values)
        {
            Finding Issue(string code,string detail)=>new(e.Id,code,detail,
                e.Meta.Exception.Split(',',StringSplitOptions.TrimEntries).Contains(code,StringComparer.OrdinalIgnoreCase));
            Resolve(e.Id);
            if (Problems.TryGetValue(e.Id,out var problem)) yield return Issue(problem,e.Title);
            foreach(var dep in Dependencies(e).Distinct())
                if (!Entries.ContainsKey(dep)) yield return Issue("missing",dep.ToString()[..8]);
            if (e.Meta.Role is Role.Mystery or Role.Plot && !e.Meta.Complete) yield return Issue("unresolved",e.Title);
            foreach (var fact in e.Info.Facts)
            {
                if (fact.Binding is { From:Guid a, To:Guid b } && Resolve(a) is { } from && Resolve(b) is { } to && from.Year>to.LastYear)
                    yield return Issue("range",fact.Name);
            }
            foreach(var g in e.Info.Facts.Where(x=>x.Target==null && x.Binding?.Unset!=true).GroupBy(x=>(x.Name,x.Perspective,x.Canon)))
            {
                var rows=g.ToList();
                bool overlap=false;
                for(int i=0;i<rows.Count && !overlap;i++)
                    for(int j=i+1;j<rows.Count;j++)
                    {
                        var a=rows[i]; var b=rows[j];
                        if (a.Value==b.Value || a.Until<b.Since || b.Until<a.Since) continue;
                        if (a.Binding?.From!=null || b.Binding?.From!=null || a.Binding?.To!=null || b.Binding?.To!=null) continue;
                        overlap=true;
                        break;
                    }
                if (overlap) yield return Issue("overlap",g.Key.Name);
            }
            foreach (var rule in rules.Where(r=>r.Info.Categories==e.Info.Kind && !r.Meta.Complete && r.Id!=e.Id))
                foreach (var required in rule.Info.Facts)
                {
                    var values=e.Info.Facts.Where(f=>f.Name==required.Name && f.Binding?.Unset!=true).ToList();
                    if (values.Count==0 || (required.Value=="!" && values.Count!=1))
                        yield return Issue("rule",rule.Title+" · "+required.Name);
                }
        }
    }

    public static string Generate(string input,int seed)
    {
        // One table per line, one equally likely choice per pipe-separated column.
        var state=unchecked((uint)seed);
        var output=new List<string>();
        foreach (var line in input.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            var choices=line.Split('|',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            if (choices.Length==0) continue;
            state=unchecked(1664525u*state+1013904223u);
            output.Add(choices[(int)(((ulong)state*(uint)choices.Length)>>32)]);
        }
        return string.Concat(output);
    }
}
