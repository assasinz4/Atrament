namespace Atrament.Core;

public sealed partial class Workspace
{
    public List<Connection> Connections(Guid page,long? year=null)
    {
        using var cmd=Command("""
            SELECT f.id,p.id,p.title,p.trashed,
                CASE WHEN f.target=$id AND f.inverse<>'' THEN f.inverse ELSE f.name END,
                f.target=$id, f.since,f.until,f.binding
            FROM facts f JOIN pages p ON p.id=CASE WHEN f.owner=$id THEN f.target ELSE f.owner END
            WHERE (f.owner=$id OR f.target=$id) AND f.target IS NOT NULL AND p.space=$w
            AND ($year IS NULL OR ((f.since IS NULL OR f.since<=$year) AND (f.until IS NULL OR f.until>=$year)))
            ORDER BY p.title,f.name
            """,("$id",page.ToString()),("$w",Space),("$year",(object?)year ?? DBNull.Value));
        using var rows=cmd.ExecuteReader();
        var result=new List<Connection>();
        while(rows.Read())
        {
            var owned=!rows.GetBoolean(5);
            var direction=rows.IsDBNull(8) ? Direction.Forward :
                System.Text.Json.JsonSerializer.Deserialize<Binding>(rows.GetString(8))?.Direction??Direction.Forward;
            var incoming=direction==Direction.Reverse ? owned : !owned;
            result.Add(new(Guid.Parse(rows.GetString(0)),Guid.Parse(rows.GetString(1)),rows.GetString(2),
                rows.GetBoolean(3),rows.GetString(4),incoming,rows.IsDBNull(6)?null:rows.GetInt64(6),rows.IsDBNull(7)?null:rows.GetInt64(7),owned,direction));
        }
        return result;
    }

    // Traverse only explicit incoming edges, retaining a shortest path for each reachable page.
    public Dictionary<Guid,Connection> Impact(Guid root,long? year=null)
    {
        var seen=new HashSet<Guid>{root};
        var pending=new Queue<Guid>();
        pending.Enqueue(root);
        var paths=new Dictionary<Guid,Connection>();
        while (pending.TryDequeue(out var current))
            foreach (var edge in Connections(current,year))
                if ((edge.Incoming || edge.Direction==Direction.Undirected) && !edge.Trashed && seen.Add(edge.Other))
                {
                    paths.Add(edge.Other,edge);
                    pending.Enqueue(edge.Other);
                }
        return paths;
    }
}
