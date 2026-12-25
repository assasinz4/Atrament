namespace Atrament.Core;

public static class Hierarchy
{
    public static IEnumerable<(PageInfo Item,int Depth)> Tree(IReadOnlyList<PageInfo> items,ISet<Guid> folded)
    {
        var children=items.ToLookup(p=>p.Parent);
        var ids=items.Select(p=>p.Id).ToHashSet();
        var stack=new Stack<(PageInfo Item,int Depth)>();
        foreach (var item in items.Reverse())
            if (item.Parent is not Guid parent || !ids.Contains(parent)) stack.Push((item,0));
        while (stack.TryPop(out var row))
        {
            yield return row;
            if (!folded.Contains(row.Item.Id))
                foreach (var child in children[row.Item.Id].Reverse()) stack.Push((child,row.Depth+1));
        }
    }

    public static HashSet<Guid> Descendants(IEnumerable<PageInfo> items,Guid id)
    {
        var children=items.ToLookup(p=>p.Parent);
        var result=new HashSet<Guid>();
        var stack=new Stack<Guid>();
        stack.Push(id);
        while (stack.TryPop(out var next))
            if (result.Add(next)) foreach (var child in children[next]) stack.Push(child.Id);
        return result;
    }
}
