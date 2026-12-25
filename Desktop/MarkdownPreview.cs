using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using System.Text.RegularExpressions;

namespace Atrament;

internal sealed partial class Shell
{
    private Guid? sourcePage;
    private bool InSource=>sourcePage!=null&&page?.Id==sourcePage;
    private static double BodySize(Block b)=>b.Kind==BlockTypes.Heading?new[]{28,24,21,19,17,16}[(b.Layout?.Level??1)-1]:16;
    private Control MarkerLabel(string marker,TextBox box)
    {
        var bullet=Label(marker is "-" or "*" or "+"?"•":marker,box.FontSize,Muted);
        bullet.Margin=new Thickness(7,3,0,0);bullet.VerticalAlignment=VerticalAlignment.Top;
        return bullet;
    }
    private void ToggleMarkdown()
    {
        if(page==null||!Flush())return;
        var i=Math.Clamp(activeBlock,0,fields.Count-1);
        var b=page.Blocks[i];int caret=fields[i].CaretIndex;
        if(DocumentCommands.Convertible(b)){
            var source=InSource?fields[i].Text??"":MarkdownDocument.Source(b);
            caret=MarkdownDocument.MapCaret(source,b.Text,caret,InSource);
        }
        sourcePage=InSource?null:page.Id;
        ShowEditor(i,caret);
    }
    // The source view is a different input projection of the native blocks.
    // Keep a native snapshot on every keystroke so autosave and close never depend on a mode switch.
    private Control SourceRow(Block initial,int index,int stamp)
    {
        var box=Field(MarkdownDocument.Source(initial),"",16);
        box.FontFamily=new FontFamily("Consolas");
        box.Name="MarkdownLine";box.Padding=new Thickness(7,3);box.MinHeight=27;box.LineHeight=box.FontSize*1.3;fields.Add(box);
        box.GotFocus+=(_,_)=>{if(stamp==generation){activeBlock=index;titleWasActive=false;}};
        box.PropertyChanged+=(_,e)=>{
            if(e.Property!=TextBox.TextProperty || stamp!=generation || page is not {ReadOnly:false})return;
            string text=(box.Text??"").ReplaceLineEndings("\n");
            var parsed=MarkdownDocument.Parse(text);
            var before=page.Blocks[index];
            if(before.References.Count>0 && parsed[0].Kind==BlockTypes.Sheet)
                parsed=[Block.New() with {Text=text}];
            var blocks=page.Blocks.ToList();
            parsed[0]=MarkdownDocument.Apply(before,parsed[0]);
            if(parsed.Count==1 && DocumentCommands.Convertible(parsed[0]))
                parsed[0]=parsed[0] with {MarkdownSource=text};
            blocks.RemoveAt(index);blocks.InsertRange(index,parsed);
            inlineChanged=true;
            Changed(page with {Blocks=blocks},before.Id);
            if(parsed.Count>1||parsed[0].Kind==BlockTypes.Sheet){
                var destination=index+parsed.Count-1;
                // Invalidate the previous controls before another input can address shifted indices.
                generation++;
                var revision=generation;
                Dispatcher.UIThread.Post(()=>{if(generation==revision)ShowEditor(destination,int.MaxValue);},DispatcherPriority.Input);
            }
        };
        box.AddHandler(KeyDownEvent,(_,e)=>{
            if(stamp!=generation||page==null)return;
            if(e.Key==Key.Enter && !page.ReadOnly && (e.KeyModifiers==PrimaryModifier ||
                e.KeyModifiers==KeyModifiers.None && page.Blocks[index].Layout?.Fence==null)){
                e.Handled=true;
                var value=box.Text??"";
                var at=Math.Min(box.SelectionStart,box.SelectionEnd);
                var end=Math.Max(box.SelectionStart,box.SelectionEnd);
                if(e.KeyModifiers==PrimaryModifier || at==value.Length){Insert(Block.New(),index+1);return;}
                var blocks=page.Blocks.ToList();var current=blocks[index];
                blocks[index]=MarkdownDocument.Apply(current,MarkdownDocument.Line(value[..at]));
                blocks.Insert(index+1,MarkdownDocument.Line(value[end..]));
                Changed(page with {Blocks=blocks});ShowEditor(index+1);return;
            }
            if(e.KeyModifiers==0&&box.SelectionStart==box.SelectionEnd){
                if(e.Key==Key.Left&&box.CaretIndex==0&&index>0){FocusField(index-1,int.MaxValue);e.Handled=true;}
                if(e.Key==Key.Right&&box.CaretIndex==box.Text?.Length&&index+1<fields.Count){FocusField(index+1);e.Handled=true;}
            }
        },RoutingStrategies.Tunnel);
        return new Border {Child=box,Margin=new Thickness(0,0,34,0)};
    }

    private void AttachMarkdown(TextBox box,int index,int stamp)
    {
        box.AddHandler(TextInputEvent,(_,e)=>{
            if(picking!=null||e.Handled||stamp!=generation||page is not {ReadOnly:false}||string.IsNullOrEmpty(e.Text)||
                box.SelectionStart!=box.SelectionEnd||selection!=null||
                box.GetVisualDescendants().OfType<RichPresenter>().Any(p=>!string.IsNullOrEmpty(p.PreeditText)))return;
            var original=page.Blocks[index];
            if(original.Layout?.Fence!=null)return;
            int caret=box.CaretIndex;
            string input=e.Text;
            if(!" *_~=`)>]$".Contains(input[^1]) && input.Length==1)return;
            var raw=original.Text[..caret]+input;
            if(original.Kind==BlockTypes.Paragraph && original.Layout?.Marker is not {Length:>0} &&
                (raw is "* " or "- " or "+ " or "> " or "# " or "## " or "### " or "#### " or "##### " or "###### " ||
                 Regex.IsMatch(raw,@"^\d{1,9}[.)] $"))){
                var parsed=MarkdownDocument.Line(raw);
                var suffix=Paragraphs.Slice(original,caret,original.Text.Length);
                var next=MarkdownDocument.Apply(original,parsed);
                ApplyTyping(Paragraphs.Concat(next with {Links=null},suffix),0);return;
            }
            if(original.Layout?.Marker is {Length:>0} && raw is "[ ] " or "[x] " or "[X] "){
                var suffix=Paragraphs.Slice(original,caret,original.Text.Length);
                ApplyTyping(suffix with {Kind=BlockTypes.Task,Done=raw[1]!=' '},0);return;
            }
            if(input.Length>1&&caret==0&&original.Text.Length==0 && MarkdownDocument.LooksFormatted(input)){
                var parts=MarkdownDocument.Parse(input);
                if(parts.Count>1){
                    parts[0]=MarkdownDocument.Apply(original,parts[0]);
                    var blocks=page.Blocks.ToList();blocks.RemoveAt(index);blocks.InsertRange(index,parts);
                    e.Handled=true;Changed(page with {Blocks=blocks});ShowEditor(index+parts.Count-1,int.MaxValue);return;
                }
                ApplyTyping(MarkdownDocument.Apply(original,parts[0]),parts[0].Text.Length);return;
            }
            if(raw.Length<3 || raw[^1]==' ')return;
            // Consume only the new, complete suffix. Existing rich text and explicit page links outside it stay untouched.
            var suffixMatch=InlineEnd.Match(raw);
            if(!suffixMatch.Success)return;
            int start=suffixMatch.Index;
            if(start>caret || start>0 && (raw[start-1]=='\\'||raw[start-1]==raw[start]||raw[start]=='['&&raw[start-1]=='!'))return;
            if(original.References.Any(l=>l.Start<caret&&l.End>start) || original.Urls?.Any(l=>l.Start<caret&&l.End>start)==true)return;
            var inner=MarkdownDocument.Line(raw[start..]);
            if(raw[start]=='[' && inner.Urls==null && raw.EndsWith(')'))
            {
                inner=work!.NoteIndex(page,false).ResolveMarkup(page.Id,inner);
                inlineChanged|=inner.References.Count>0;
            }
            if(inner.Spans.Count==0 && inner.Urls==null && inner.References.Count==0)return;
            var before=Paragraphs.Slice(original,0,start);
            var after=Paragraphs.Slice(original,caret,original.Text.Length);
            var result=Paragraphs.Concat(Paragraphs.Concat(before,inner),after);
            if(start==0&&caret==original.Text.Length)result=result with {MarkdownSource=raw};
            ApplyTyping(result,start+inner.Text.Length);
            void ApplyTyping(Block b,int pos){
                e.Handled=true;var blocks=page.Blocks.ToArray();blocks[index]=b;
                Changed(page with {Blocks=blocks});ShowEditor(index,pos);
                if(b.Spans.Count>0)endStyle=(b.Id,pos);
            }
        },RoutingStrategies.Tunnel);
    }
    private (Guid Id,int At)? endStyle;
    private static readonly Regex InlineEnd=new(@"(?:\*\*[^*\n]+\*\*|__[^_\n]+__|~~[^~\n]+~~|==[^=\n]+==|`[^`\n]+`|\*[^*\n]+\*|_[^_\n]+_|\[[^\]\n]+\]\([^)]+\)|\$[^$\n]+\$)\z",RegexOptions.NonBacktracking);

    private Block EditBody(Block b,string value)
    {
        var pending=endStyle;endStyle=null;
        if(pending is {} end && end.Id==b.Id && value.Length>b.Text.Length && end.At<=b.Text.Length &&
            value.StartsWith(b.Text[..end.At],StringComparison.Ordinal)&&value.EndsWith(b.Text[end.At..],StringComparison.Ordinal)){
            var added=Block.New() with {Text=value.Substring(end.At,value.Length-b.Text.Length)};
            return Paragraphs.Concat(Paragraphs.Concat(Paragraphs.Slice(b,0,end.At),added),Paragraphs.Slice(b,end.At,b.Text.Length));
        }
        return b.Edit(value);
    }
}
