using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private TreeEdit? lastTree;
    private int previousSort;
    private readonly List<(Button Button,PageInfo Page)> treeTargets=[];

    private void NewFolder(Guid? parent=null)
    {
        if(work==null || !Flush())return;
        var name=Box();
        Form(t["newFolder"],new StackPanel {Children={Input("name",name)}},()=>
        {
            if(string.IsNullOrWhiteSpace(name.Text))return false;
            page=work.Save(Page.New() with {Title=name.Text.Trim(),Parent=parent,Folder=true});
            if(parent.HasValue)folded.Remove(parent.Value);
            view=View.Pages;lastTree=null;Draw();return true;
        });
    }

    private void MoveTree(Guid id,Guid? parent,Guid? relative=null,bool after=false)
    {
        if(work==null || !Flush())return;
        var ordered=Sorted(work.List()).Select(x=>x.Id).ToList();
        if(relative is Guid target)
        {
            if(id==target)return;
            ordered.Remove(id);
            ordered.Insert(ordered.IndexOf(target)+(after?1:0),id);
        }
        lastTree=work.Relocate(id,parent,relative==null?null:ordered);
        previousSort=sortMode;
        if(relative!=null)sortMode=2;
        if(parent.HasValue)folded.Remove(parent.Value);
        histories.Remove(id);
        if(page?.Id==id)page=work.Load(id);
        Draw();
    }
    private void UndoTree()
    {
        if(lastTree==null || work==null || !Flush())return;
        var id=lastTree.Moved;
        work.ApplyTree(lastTree);lastTree=null;
        if(page?.Id==id)page=work.Load(id);
        sortMode=previousSort;folded.Clear();Draw();
    }
    private void AttachTreeDrag(Button button,PageInfo item)
    {
        treeTargets.Add((button,item));
        Point? start=null;
        Button? highlighted=null;
        PageInfo? target=null;
        bool moving=false;
        int zone=0;
        void Reset()
        {
            if(highlighted!=null)
            {
                highlighted.BorderThickness=new Thickness(0);highlighted.BorderBrush=Brushes.Transparent;
                highlighted.Background=page?.Id==target?.Id?Tint:Brushes.Transparent;
            }
            highlighted=null;target=null;
        }
        button.AddHandler(PointerPressedEvent,(_,e)=>
        {
            if(!item.Locked && e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
            { start=e.GetPosition(links);moving=false; }
        },RoutingStrategies.Tunnel);
        button.AddHandler(PointerMovedEvent,(_,e)=>
        {
            if(start is not Point from || !e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)return;
            var pt=e.GetPosition(links);
            if(!moving && Math.Abs(pt.Y-from.Y)<6)return;
            moving=true;e.Pointer.Capture(button);e.Handled=true;
            Reset();
            foreach(var (other,doc) in treeTargets)
            {
                var p=e.GetPosition(other);
                if(doc.Id==item.Id || p.Y<0 || p.Y>other.Bounds.Height || p.X< -30 || p.X>other.Bounds.Width)continue;
                zone=p.Y<8?-1:p.Y>other.Bounds.Height-8?1:0;
                highlighted=other;target=doc;
                other.BorderBrush=Accent;
                other.BorderThickness=zone<0?new Thickness(0,3,0,0):zone>0?new Thickness(0,0,0,3):new Thickness(1);
                if(zone==0)other.Background=Tint;
                break;
            }
        },RoutingStrategies.Tunnel);
        button.AddHandler(PointerReleasedEvent,(_,e)=>
        {
            start=null;
            if(!moving)return;
            moving=false;e.Handled=true;
            var dest=target;Reset();e.Pointer.Capture(null);
            if(dest==null)return;
            Guard(()=>MoveTree(item.Id,zone==0?dest.Id:dest.Parent,zone==0?null:dest.Id,zone>0));
        },RoutingStrategies.Tunnel);
        button.PointerCaptureLost+=(_,_)=>{start=null;moving=false;Reset();};
    }
}
