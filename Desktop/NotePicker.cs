using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private Canvas linkLayer=new();
    private sealed class LinkPick(TextBox box,int index,int start,Block before,int end,NoteLinks notes)
    {
        public readonly TextBox Box=box;
        public readonly int Index=index,Start=start,End=end;
        public readonly Block Before=before;
        public NoteLinks Notes=notes;
        public bool Full;
        public int Selected;
        public string Query="";
        public LinkChoice[] Items=[];
    }
    private LinkPick? picking;

    private void HideLinks()
    {
        picking=null;
        linkLayer.Children.Clear();
    }

    private void AddNoteLink()
    {
        if(page is not {ReadOnly:false} || InSource || activeBlock>=fields.Count || selection!=null ||
            !DocumentCommands.Convertible(page.Blocks[activeBlock]))return;
        var box=fields[activeBlock];
        int start=Math.Min(box.SelectionStart,box.SelectionEnd),end=Math.Max(box.SelectionStart,box.SelectionEnd);
        var original=page.Blocks[activeBlock];
        BeginLink(box,activeBlock,start,end,original,original.Text[start..end]);
    }

    private void BeginLink(TextBox box,int index,int start,int end,Block before,string query)
    {
        HideLinks();
        var notes=work!.NoteIndex(page,false);
        box.Focus();
        box.SelectionStart=start;
        box.SelectionEnd=box.Text!.Length-(before.Text.Length-end);
        box.SelectedText="[["+query;
        box.SelectionStart=box.SelectionEnd=box.CaretIndex=start+2+query.Length;
        if(end>start && query==before.Text[start..end])
        {
            box.SelectionStart=start+2;
            box.SelectionEnd=start+2+query.Length;
        }
        picking=new(box,index,start,before,end,notes);
        UpdateLinks();
    }

    private void AttachWiki(TextBox box,int index,int stamp)
    {
        if(box.IsReadOnly)return;
        (Block Value,int Start,int End)? selected=null;
        box.AddHandler(TextInputEvent,(_,e)=>
        {
            if(e.Handled||stamp!=generation||page is not {ReadOnly:false}||string.IsNullOrEmpty(e.Text)||
                selection!=null||page.Blocks[index].Layout?.Fence!=null)return;
            if(picking?.Box==box)return;
            var saved=selected;selected=null;
            if(!e.Text.StartsWith('['))return;
            var b=page.Blocks[index];
            var start=Math.Min(box.SelectionStart,box.SelectionEnd);
            var end=Math.Max(box.SelectionStart,box.SelectionEnd);
            bool two=e.Text.StartsWith("[[",StringComparison.Ordinal);
            if(!two && (start==0 || b.Text[start-1]!='[' || start!=end))
            {
                if(end>start && e.Text=="[")selected=(b,start,end);
                return;
            }
            int from=two?start:start-1;
            if(from>0 && b.Text[from-1] is '\\' or '!')return;
            var before=b;
            if(!two && saved is {} prior && prior.Start==from &&
                b.Text==prior.Value.Text[..from]+"["+prior.Value.Text[prior.End..])
                (before,end)=(prior.Value,prior.End);
            else if(!two)
            {
                before=Paragraphs.Concat(Paragraphs.Slice(b,0,from),Paragraphs.Slice(b,start,b.Text.Length));
                end=from;
            }
            string query=e.Text[(two?2:1)..];
            if(query.IndexOfAny(['\r','\n'])>=0 || query.Contains("]]",StringComparison.Ordinal)&&!query.EndsWith("]]",StringComparison.Ordinal))return;
            if(query.Length==0 && end>from)query=before.Text[from..end];
            e.Handled=true;
            Guard(()=>BeginLink(box,index,from,end,before,query));
        },RoutingStrategies.Tunnel);
        bool queued=false;
        box.PropertyChanged+=(_,e)=>
        {
            if(picking?.Box!=box || queued || (e.Property!=TextBox.CaretIndexProperty && e.Property!=TextBox.TextProperty))return;
            queued=true;
            Dispatcher.UIThread.Post(()=>{
                queued=false;
                if(stamp==generation && picking?.Box==box)Guard(UpdateLinks);
            },DispatcherPriority.Input);
        };
        box.LostFocus+=(_,_)=>{if(picking?.Box==box)HideLinks();};
        box.PointerPressed+=(_,_)=>{if(picking?.Box==box)HideLinks();};
    }

    private void UpdateLinks()
    {
        if(picking is not {} p || page==null)return;
        var box=p.Box;var text=box.Text??"";
        int caret=Math.Max(box.SelectionStart,box.SelectionEnd);
        if(caret<p.Start+2 || caret>text.Length || text.Substring(p.Start,2)!="[[" ||
            text[caret..]!=p.Before.Text[p.End..]){HideLinks();return;}
        string input=text[(p.Start+2)..caret];
        bool closed=input.EndsWith("]]",StringComparison.Ordinal);
        string query=input.TrimEnd(']');
        if(query.IndexOfAny(['\n','\r','[',']'])>=0){HideLinks();return;}
        if(!p.Full && query.Contains('^')){p.Notes=work!.NoteIndex(page);p.Full=true;}
        if(p.Query!=query)p.Selected=0;
        p.Query=query;
        p.Items=p.Notes.Find(page.Id,query).ToArray();
        if(p.Selected>=p.Items.Length)p.Selected=0;
        if(closed)
        {
            var exact=p.Items.Where(x=>x.Exact).Take(2).ToList();
            if(exact.Count==1)AcceptLink(exact[0]);
            else if(exact.Count==0)HideLinks();
            else DrawLinks(p);
            return;
        }
        DrawLinks(p);
    }

    private void DrawLinks(LinkPick p)
    {
        linkLayer.Children.Clear();
        var rows=new StackPanel {Spacing=2};
        int top=Math.Max(0,p.Selected-4);
        foreach(var (item,i) in p.Items.Select((v,i)=>(v,i)).Skip(top).Take(6))
        {
            var text=item.Create?L("Yeni sayfa oluştur","Create page")+"  ·  "+item.Label:DisplayName(item.Path);
            string badge=item.Create?"↗":item.Kind==BlockTypes.Heading?"#":item.Kind=="page"?"▤":"¶";
            var row=new Border {Padding=new Thickness(9,6),CornerRadius=new CornerRadius(4),
                Background=i==p.Selected?Tint:Brushes.Transparent,Cursor=new Cursor(StandardCursorType.Hand),
                Child=GridOf("24,*","Auto",(Label(badge,14,Accent,true),0,0),(Label(text.ReplaceLineEndings(" "),14,Ink),1,0))};
            row.PointerPressed+=(_,e)=>{
                if(!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)return;
                e.Handled=true;Guard(()=>AcceptLink(item));
            };
            rows.Children.Add(row);
        }
        if(p.Items.Length==0)rows.Children.Add(Label(t["emptyList"],13,Muted));
        var footer=Label(L("# Başlık    ## Tümü    ^ Blok    | Etiket","# Heading    ## All    ^ Block    | Label"),12,Muted);
        footer.Margin=new Thickness(9,6);
        rows.Children.Add(footer);
        var card=new Border {Name="LinkSuggestions",Child=rows,Padding=new Thickness(5),CornerRadius=new CornerRadius(8),
            BorderThickness=new Thickness(1),BorderBrush=Rule,Background=Paper,Width=Math.Clamp(linkLayer.Bounds.Width-12,180,390)};
        linkLayer.Children.Add(card);
        card.Measure(new Size(card.Width,double.PositiveInfinity));
        var presenter=p.Box.GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
        var cursor=presenter?.TextLayout.HitTestTextPosition(p.Box.CaretIndex)??default;
        var point=presenter?.TranslatePoint(cursor.BottomLeft,linkLayer)??default;
        Canvas.SetLeft(card,Math.Max(0,Math.Min(point.X,linkLayer.Bounds.Width-card.Width-5)));
        Canvas.SetTop(card,Math.Max(0,point.Y+card.DesiredSize.Height+6<=linkLayer.Bounds.Height?
            point.Y+5:point.Y-cursor.Height-card.DesiredSize.Height-5));
    }

    private void PickKey(KeyEventArgs e)
    {
        if(picking is not {} p || e.KeyModifiers!=0 || e.Key is not (Key.Up or Key.Down or Key.Enter or Key.Tab or Key.Escape))return;
        e.Handled=true;
        if(e.Key==Key.Escape)
        {
            HideLinks();
            var blocks=page!.Blocks.ToArray();blocks[p.Index]=p.Before;
            Changed(page with {Blocks=blocks});ShowEditor(p.Index,p.End);return;
        }
        UpdateLinks();
        if(picking!=p || p.Items.Length==0)return;
        if(e.Key is Key.Up or Key.Down)
        {
            p.Selected=(p.Selected+(e.Key==Key.Down?1:-1)+p.Items.Length)%p.Items.Length;
            DrawLinks(p);return;
        }
        var choice=p.Items[p.Selected];
        if(e.Key==Key.Tab && choice.Kind=="page" && !choice.Create)
        {
            p.Box.SelectionStart=p.Start+2;p.Box.SelectionEnd=p.Start+2+p.Query.Length;
            p.Box.SelectedText=choice.Path+"#";UpdateLinks();return;
        }
        AcceptLink(choice);
    }

    private void AcceptLink(LinkChoice item)
    {
        if(picking is not {} p || page is not {ReadOnly:false})return;
        var alias=p.Query.Split('|',2).ElementAtOrDefault(1)?.Trim();
        var selected=p.Before.Text[p.Start..p.End];
        var label=!string.IsNullOrWhiteSpace(alias)?alias:!string.IsNullOrWhiteSpace(selected)?selected:DisplayName(item.Label);
        var blocks=page.Blocks.ToArray();blocks[p.Index]=p.Before;
        var before=page with {Blocks=blocks};
        if(item.Create)
        {
            var saved=work!.CreateLinkedNote(before,p.Index,p.Start,p.End,item.Label,label);
            CurrentHistory.Record(before);
            page=saved;dirty=false;autosave.Stop();lastTree=null;status.Text=t["saved"];
            RefreshList();UpdateTabs();
        }
        else
        {
            var updated=blocks.ToArray();
            updated[p.Index]=NoteLinks.Insert(p.Before,p.Start,p.End,item.Target,label);
            CurrentHistory.Record(before);
            Changed(before with {Blocks=updated},record:false);
            inlineChanged=true;
            Flush();
        }
        HideLinks();
        ShowEditor(p.Index,p.Start+label.Length);
    }
}

