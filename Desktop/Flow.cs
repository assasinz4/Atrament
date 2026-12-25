using Avalonia.Input;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private static bool PlainParagraph(Block b)=>b.Kind==BlockTypes.Paragraph &&
        (b.Layout is null or {Marker:"",Fence:null,Canvas:null,Note:"",Citation:"",Caption:""});

    private static bool HasBlankEnd(Page doc)=>doc.Blocks.Count>0 &&
        PlainParagraph(doc.Blocks[^1]) && doc.Blocks[^1].Text.Length==0;

    private void BindWritingHint(Page doc,TextBox title,TextBox body)
    {
        if(doc.ReadOnly || doc.Blocks.Count!=1 || !PlainParagraph(doc.Blocks[0]))return;
        void Refresh()=>body.PlaceholderText=string.IsNullOrEmpty(title.Text) &&
            string.IsNullOrEmpty(body.Text)?t["write"]:"";
        void OnChange(object? sender,AvaloniaPropertyChangedEventArgs e)
        {
            if(e.Property==TextBox.TextProperty)Refresh();
        }
        title.PropertyChanged+=OnChange;
        body.PropertyChanged+=OnChange;
        Refresh();
    }

    private sealed class WritingSpace : Border
    {
        private readonly Action enter;
        public WritingSpace(Action enter)
        {
            this.enter=enter;
            Name="DocumentEnd";
            Height=32;
            Background=Brushes.Transparent;
            Cursor=new Cursor(StandardCursorType.Ibeam);
            PointerPressed+=(_,e)=>TryEnter(e);
        }

        public void TryEnter(PointerPressedEventArgs e)
        {
            if(e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
            var point=e.GetPosition(this);
            if(point.Y<0 || point.X<0 || point.X>=Bounds.Width)return;
            e.Handled=true;
            enter();
        }
    }

    // Continue the last page's click target through unused viewport space.
    private static ScrollViewer WritingScroll(Control content,StackPanel lastPage)
    {
        var scroll=new ScrollViewer {Content=content,Background=Brushes.Transparent};
        scroll.PointerPressed+=(_,e)=>
        {
            if(lastPage.Children.LastOrDefault() is WritingSpace space)space.TryEnter(e);
        };
        return scroll;
    }

    private void FocusField(int index,int caret=0)
    {
        var box=fields[index];
        box.Focus();
        if(page!.Blocks[index].Kind!=BlockTypes.Sheet)
        {
            var offset=Math.Clamp(caret,0,box.Text?.Length??0);
            box.CaretIndex=offset;
            box.SelectionStart=box.SelectionEnd=offset;
        }
        box.BringIntoView();
    }

    private bool MoveVertical(TextBox box,int index,int direction)
    {
        int other=index+direction;
        if(other<0 || other>=fields.Count)return false;
        var here=box.GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
        var there=fields[other].GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
        if(here==null||there==null)return false;
        var cursor=here.TextLayout.HitTestTextPosition(box.CaretIndex);
        var edge=here.TextLayout.HitTestTextPosition(direction<0?0:box.Text?.Length??0);
        if(Math.Abs(edge.Y-cursor.Y)>1)return false;
        var last=there.TextLayout.HitTestTextPosition(direction<0?fields[other].Text?.Length??0:0);
        var x=here.TranslatePoint(cursor.TopLeft,there)?.X??cursor.X;
        var hit=there.TextLayout.HitTestPoint(new Point(x,last.Center.Y));
        FocusField(other,hit.TextPosition);return true;
    }

    private void AfterTable(int index)
    {
        if(page is not {ReadOnly:false} || page.Blocks[index].Kind!=BlockTypes.Sheet) return;
        if(index+1<page.Blocks.Count && page.Blocks[index+1].Kind==BlockTypes.Paragraph)
            FocusField(index+1);
        else Insert(Block.New(),index+1);
    }

    private static bool CanJoin(Block b)=>DocumentCommands.Convertible(b)&&b.Layout?.Fence==null;

    private void ParagraphKey(TextBox box,int index,KeyEventArgs e)
    {
        if(page is not {ReadOnly:false} || box.IsReadOnly ||
           box.GetVisualDescendants().OfType<RichPresenter>().Any(x=>!string.IsNullOrEmpty(x.PreeditText))) return;
        var block=page.Blocks[index];
        var kind=block.Kind;
        if(e.KeyModifiers==0 && box.SelectionStart==box.SelectionEnd && (e.Key is Key.Up or Key.Down) &&
           MoveVertical(box,index,e.Key==Key.Up?-1:1)){e.Handled=true;return;}
        if(e.Key==Key.Enter && e.KeyModifiers==PrimaryModifier)
        {
            e.Handled=true;
            Insert(Block.New(kind==BlockTypes.Task ? BlockTypes.Task : BlockTypes.Paragraph),index+1);
            return;
        }
        if(e.KeyModifiers!=KeyModifiers.None)return;
        if(block.Layout?.Fence!=null && e.Key==Key.Enter)return;
        var start=Math.Min(box.SelectionStart,box.SelectionEnd);
        var end=Math.Max(box.SelectionStart,box.SelectionEnd);
        if((e.Key==Key.Back && start==0&&end==0 || e.Key==Key.Enter&&block.Text.Length==0) &&
            (block.Layout?.Marker is {Length:>0} || kind is BlockTypes.Quote or BlockTypes.Task or BlockTypes.Heading)){
            e.Handled=true;SetBlock(index,DocumentCommands.Convert(block,BlockTypes.Paragraph));return;
        }
        if(e.Key==Key.Enter)
        {
            if(block.Text.StartsWith("```")&&block.Text.IndexOf('`',3)<0&&start==block.Text.Length){
                e.Handled=true;SetBlock(index,MarkdownDocument.Apply(block,MarkdownDocument.Parse(block.Text)[0]));return;
            }
            e.Handled=true;
            inlineChanged|=page.Blocks[index].References.Count>0;
            Changed(page.Split(index,start,end));
            ShowEditor(index+1);
            return;
        }
        if(start!=end) return;
        var previous=start==0 && index>0;
        var next=end==page.Blocks[index].Text.Length && index+1<fields.Count;
        if (previous && e.Key==Key.Left)
        {
            e.Handled=true;
            FocusField(index-1,page.Blocks[index-1].Text.Length);
        }
        else if (next && e.Key==Key.Right)
        {
            e.Handled=true;
            FocusField(index+1);
        }
        else if (DocumentCommands.Convertible(block) && block.Layout?.Fence==null &&
            ((previous && e.Key==Key.Back && CanJoin(page.Blocks[index-1])) ||
             (next && e.Key==Key.Delete && CanJoin(page.Blocks[index+1]))))
        {
            e.Handled=true;
            int left=e.Key==Key.Back ? index-1 : index;
            inlineChanged|=page.Blocks[left].References.Count>0 || page.Blocks[left+1].References.Count>0;
            var position=page.Blocks[left].Text.Length;
            var blocks=page.Blocks.ToList();
            if(blocks[left+1].Layout is {} info && (info.Note!="" || info.Citation!="" || info.Canvas!=null)){
                FocusField(left+1);return;
            }
            blocks[left]=Paragraphs.Concat(blocks[left],blocks[left+1]);
            blocks.RemoveAt(left+1);
            Changed(page with {Blocks=blocks});
            ShowEditor(left,position);
        }
    }
}
