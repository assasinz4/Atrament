using System.Text.RegularExpressions;

namespace Atrament.Core;

public sealed partial class Workspace
{
    public Dictionary<Guid,HashSet<Guid>> References()
    {
        var index=Index();
        var links=index.Entries.Keys.ToDictionary(x=>x,_=>new HashSet<Guid>());
        foreach (var e in index.Entries.Values)
        {
            foreach(var id in WorldIndex.Dependencies(e)) if (id!=e.Id) links[e.Id].Add(id);
            if(e.Parent.HasValue) links[e.Id].Add(e.Parent.Value);
        }
        using(var command=Command("SELECT DISTINCT b.page,l.target FROM text_links l JOIN blocks b ON l.block=b.id"))
        using(var linked=command.ExecuteReader())
            while(linked.Read())
                if(links.TryGetValue(Guid.Parse(linked.GetString(0)),out var outgoing))
                    outgoing.Add(Guid.Parse(linked.GetString(1)));
        using(var sketches=Command("SELECT page,presentation FROM blocks WHERE presentation IS NOT NULL"))
        using(var reader=sketches.ExecuteReader())
            while(reader.Read())
                if(links.TryGetValue(reader.GetGuid(0),out var targets))
                    foreach(var card in System.Text.Json.JsonSerializer.Deserialize<Presentation>(reader.GetString(1))?.Canvas?.Cards??[])
                        if(card.Page is Guid link)targets.Add(link);
        var sheets=Sheets().Select(x=>x.Id).ToList();
        if(sheets.Count==0) return links;
        using var cmd=Command("SELECT b.id,b.page,b.content FROM blocks b JOIN pages p ON p.id=b.page WHERE p.space=$s AND b.kind='sheet' AND NOT p.trashed",("$s",Space));
        using var rows=cmd.ExecuteReader();
        var owners=new Dictionary<Guid,Guid>();
        var refs=new List<(Guid Page,Guid Target)>();
        while (rows.Read())
        {
            var owner=Guid.Parse(rows.GetString(1));
            owners.Add(Guid.Parse(rows.GetString(0)),owner);
            foreach(var cell in rows.GetString(2).Split('\t','\n').Where(x=>x.StartsWith('=')))
                foreach(Match m in Regex.Matches(cell,@"\[([0-9A-Fa-f-]{32,36})\]"))
                    if(Guid.TryParse(m.Groups[1].Value,out var target)) refs.Add((owner,target));
        }
        rows.Close();
        using var redirects=Command("SELECT retired,retained FROM block_redirects");
        using var aliases=redirects.ExecuteReader();
        var map=new Dictionary<Guid,Guid>();
        while(aliases.Read()) map.Add(Guid.Parse(aliases.GetString(0)),Guid.Parse(aliases.GetString(1)));
        foreach(var (page,id) in refs)
        {
            var key=id;
            var seen=new HashSet<Guid>();
            while(seen.Add(key) && map.TryGetValue(key,out var next)) key=next;
            if(owners.TryGetValue(key,out var source) && source!=page) links[page].Add(source);
        }
        return links;
    }
}
