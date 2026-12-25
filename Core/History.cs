namespace Atrament.Core;

public sealed class History
{
    private readonly List<Page> undo=[], redo=[];
    private Guid? typing;
    private long time;
    public bool CanUndo => undo.Count>0;
    public bool CanRedo => redo.Count>0;

    public void Record(Page before,Guid? field=null)
    {
        var now=Environment.TickCount64;
        if (field==null || field!=typing || now-time>800)
        {
            undo.Add(before);
            if (undo.Count>100) undo.RemoveAt(0);
        }
        time=now;
        typing=field;
        redo.Clear();
    }

    public Page Step(Page current,bool forward)
    {
        var from=forward ? redo : undo;
        var to=forward ? undo : redo;
        if (from.Count==0) return current;
        var restore=from[^1];
        if (restore.Id!=current.Id) throw new InvalidOperationException("Page mismatch");
        from.RemoveAt(from.Count-1);
        to.Add(current);
        typing=null;
        return current with { Title=restore.Title,Blocks=restore.Blocks,Parent=restore.Parent,Data=restore.Data };
    }
}
