using Avalonia.Input;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private Target? pendingTarget;
    private void TakeTarget(Block block,string locator="")
    {
        if(!Flush()) return;
        pendingTarget=new(page!.Id,block.Id,locator);
        status.Text="✓ "+t["target"];
        ToolTip.SetTip(status,t["targetReady"]);
    }
    private static Target ToTarget(TextLink link)=>new(link.Target,link.Destination??Guid.Empty,link.Locator);
    private void UseTarget(int index,bool live,int start=0,int end=0)
    {
        if(!Flush() || page!.ReadOnly) return;
        if(pendingTarget is not Target target) {Error(t["copyTarget"]);return;}
        var (owner,block)=work!.ResolveBlock(target)??throw new InvalidOperationException(t["lostTarget"]);
        if(live && block.Kind==BlockTypes.Reference) throw new InvalidOperationException(t["lostTarget"]);
        if(end>start && !live)
        {
            var blocks=page.Blocks.ToArray();
            var b=blocks[index].Mark(start,end,owner.Id);
            blocks[index]=b with {Links=b.References.Select(x=>x.Start==start?x with {Destination=block.Id,Locator=target.Locator}:x).ToArray()};
            Changed(page with {Blocks=blocks});ShowEditor(index,end);
        }
        else
        {
            var caption=DisplayName(owner.Title)+" · "+(target.Locator.StartsWith("pdf:")?"PDF "+target.Locator.Split(':')[1]:
                target.Locator!=""?target.Locator:block.Kind==BlockTypes.Sheet?t["sheet"]:block.Text.ReplaceLineEndings(" "));
            Insert(DocumentCommands.Reference(owner.Id,block.Id,caption,live,target.Locator),index+1);
        }
    }

    private static bool CellAt(string value,Sheet sheet,out int r,out int c)
    {
        r=c=-1;
        if(value.Length<2 || !int.TryParse(value[1..],out int row)) return false;
        c=char.ToUpperInvariant(value[0])-'A';r=row-1;
        return r>=0 && c>=0 && r<sheet.Height && c<sheet.Width;
    }
    private void Jump(Target target,int offset=0)
    {
        if(!Flush())return;
        if(target.Block==Guid.Empty){OpenTab(target.Page);return;}
        var resolved=work!.ResolveBlock(target);
        if(resolved==null){OpenTab(target.Page);Error(t["lostTarget"]);return;}
        var (owner,b)=resolved.Value;
        OpenTab(owner.Id);
        var i=page!.Blocks.ToList().FindIndex(x=>x.Id==b.Id);
        int stamp=++restoreToken;
        Dispatcher.UIThread.Post(()=>
        {
            if(stamp!=restoreToken || page?.Id!=owner.Id)return;
            FocusField(i,offset);
            if(grids.TryGetValue(b.Id,out var grid) && CellAt(target.Locator,grid.Sheet,out int r,out int c))
            { grid.Cells[r,c].Focus();grid.Cells[r,c].BringIntoView(); }
            if(b.Kind==BlockTypes.File && target.Locator.StartsWith("pdf:")) Guard(()=>PdfView(b,target.Locator));
        },DispatcherPriority.Loaded);
    }
    private int restoreToken;

    private string LiveText(Block reference)
    {
        var link=reference.References.Single();
        var resolved=work!.ResolveBlock(ToTarget(link));
        if(resolved==null) return t["lostTarget"];
        var (owner,b)=resolved.Value;
        if(b.Kind==BlockTypes.Sheet && CellAt(link.Locator,Sheet.Parse(b.Text),out int r,out int c))
            return new Calculation(work.LoadSheet).Display(b.Id,r,c);
        if(link.Locator.StartsWith("pdf:"))
        {
            var parts=link.Locator.Split(':');
            if(parts.Length==3 && int.TryParse(parts[1],out int number) &&
                work.Marks(b.Id,number).FirstOrDefault(m=>m.Id.ToString()==parts[2]) is { } mark)
                return string.Join(" · ",new[]{reference.Text,mark.Quote,mark.Note}.Where(x=>x.Length>0));
            return reference.Text;
        }
        return b.Kind==BlockTypes.Query?t["results"]:b.Text;
    }

    private void ProtectPage()
    {
        if(!Flush())return;
        page=work!.Protect(page!,!page!.Locked);
        histories.Remove(page.Id);
        RefreshList();ShowEditor();
    }
    private void ConvertBlock(int i,string kind)
    {
        if(page!.ReadOnly || i<0 || i>=page.Blocks.Count || !DocumentCommands.Convertible(page.Blocks[i]))return;
        var blocks=page.Blocks.ToArray();
        blocks[i]=DocumentCommands.Convert(blocks[i],kind);
        Changed(page with {Blocks=blocks});
        ShowEditor(i,fields[i].CaretIndex);
    }
    private void ExtractDialog(int index,int? start=null,int? end=null)
    {
        if(!Flush() || page!.ReadOnly)return;
        var options=Sorted(work!.List()).Where(x=>x.Id!=page.Id && !x.Locked).ToArray();
        var target=Choices(options.Select(x=>DisplayName(x.Title)).Prepend(t["newTarget"]));
        var first=page.Blocks[index];
        var title=Box();
        title.Text=start.HasValue?first.Text[start.Value..end!.Value]:first.Kind==BlockTypes.Sheet?t["sheet"]:first.Text.Split('\n')[0];
        var name=Input("title",title);
        target.SelectionChanged+=(_,_)=>name.IsVisible=target.SelectedIndex==0;
        var mode=Choices([t["copy"],t["move"]]);
        var leave=Choices([t["noResidue"],t["staticLink"],t["liveBlock"]]);
        var count=new NumericUpDown {Minimum=1,Maximum=page.Blocks.Count-index,Value=1,FormatString="0"};
        var range=Input("blocks",count);range.IsVisible=start==null;
        Form(t["extractPage"],new StackPanel {Children={Input("target",target),name,range,mode,Input("keepHere",leave)}},()=>
        {
            if(target.SelectedIndex<0 || count.Value==null)return false;
            var result=work.Extract(page,index,(int)count.Value,target.SelectedIndex==0?null:options[target.SelectedIndex-1].Id,
                title.Text??"",mode.SelectedIndex==1,(LeaveBehind)leave.SelectedIndex,start,end);
            page=result.Source;
            histories.Clear();
            tabs[result.Destination.Id]=result.Destination.Title;
            folded.Clear();RefreshList();ShowEditor();
            return true;
        });
    }

    private Control Outline()
    {
        var list=new StackPanel();
        var rows=new List<(int Index,Border Row)>();
        foreach(var (block,index) in page!.Blocks.Select((b,i)=>(b,i)).Where(x=>x.b.Kind==BlockTypes.Heading))
        {
            var row=new Border {Background=Brushes.Transparent,Padding=new Thickness(6+10*((block.Layout?.Level??1)-1),6,4,6),Child=Label("≡   "+DisplayName(block.Text),14,Accent)};
            ToolTip.SetTip(row,t["dragHint"]);
            Point? start=null;
            row.PointerPressed+=(_,e)=>
            {
                if(!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)return;
                start=e.GetPosition(list);e.Pointer.Capture(row);row.Background=Tint;e.Handled=true;
            };
            row.PointerReleased+=(_,e)=>
            {
                if(start is not Point from)return;
                start=null;e.Pointer.Capture(null);row.Background=Brushes.Transparent;
                var y=e.GetPosition(list).Y;
                if(Math.Abs(y-from.Y)<5 || page.ReadOnly){Guard(()=>Jump(new(page.Id,block.Id)));return;}
                var dest=rows.Where(x=>x.Row.Bounds.Center.Y>y).Select(x=>x.Index).DefaultIfEmpty(page.Blocks.Count).First();
                Changed(DocumentCommands.MoveSection(page,index,dest));ShowEditor();
            };
            list.Children.Add(row);rows.Add((index,row));
        }
        return list;
    }
}
