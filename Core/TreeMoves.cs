namespace Atrament.Core;

public record Placement(Guid Id,Guid? Parent,long Order);
public record TreeEdit(string Space,Guid Moved,Placement[] Before,Placement[] After);

public sealed partial class Workspace
{
    private Placement[] Positions()=>List().OrderBy(x=>x.Id).Select(x=>new Placement(x.Id,x.Parent,x.Ordering)).ToArray();

    public TreeEdit Relocate(Guid id,Guid? parent,IReadOnlyList<Guid>? order=null)
    {
        var pages=List();
        if(pages.All(x=>x.Id!=id) || parent.HasValue && pages.All(x=>x.Id!=parent) ||
            parent is Guid p && Hierarchy.Descendants(pages.Concat(List(View.Trash)),id).Contains(p))
            throw new InvalidOperationException("Invalid parent");
        var before=Positions();
        var map=order?.Select((key,i)=>(key,i)).ToDictionary(x=>x.key,x=>x.i+1);
        if(map!=null && (map.Count!=before.Length || before.Any(x=>!map.ContainsKey(x.Id))))throw new InvalidOperationException("Order changed");
        var after=before.Select(x=>x with {Parent=x.Id==id?parent:x.Parent,Order=map==null?x.Order:map[x.Id]}).ToArray();
        return ApplyTree(new(Space,id,before,after));
    }

    // The returned edit is the inverse, including all previous sibling ranks.
    public TreeEdit ApplyTree(TreeEdit move)
    {
        if(move.Space!=Space || !Positions().SequenceEqual(move.Before) || move.Before.Length!=move.After.Length)
            throw new InvalidOperationException("Tree changed");
        using var tx=db.BeginTransaction();
        for(int i=0;i<move.Before.Length;i++)
        {
            var a=move.Before[i];var b=move.After[i];
            if(a==b)continue;
            if(a.Id!=b.Id || a.Parent!=b.Parent && (b.Id!=move.Moved || b.Parent!=null && !move.Before.Any(x=>x.Id==b.Parent)))
                throw new InvalidOperationException("Invalid tree edit");
            using var cmd=Command("""
                UPDATE pages SET parent=$p,ordering=$n,revision=revision+$change
                WHERE space=$s AND id=$i AND NOT trashed AND (locked=0 OR $change=0)
                """,("$p",(object?)b.Parent?.ToString()??DBNull.Value),("$n",b.Order),("$s",Space),("$i",b.Id.ToString()),("$change",a.Parent!=b.Parent?1:0));
            cmd.Transaction=tx;
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Protected page");
        }
        tx.Commit();
        return move with {Before=move.After,After=move.Before};
    }
}
