using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Range09=Atrament.Core.TextRange;

namespace Atrament;
internal sealed partial class Shell
{
    private Range09? selection;
    private (int I,int Offset)? dragAnchor;
    private Border? selectionTools;
    private void DismissSelectionTools()
    {
        if(selectionTools!=null)linkLayer.Children.Remove(selectionTools);
        selectionTools=null;
    }
    private void ShowSelectionTools(TextBox box,Point at)
    {
        DismissSelectionTools();
        if(!prefs.SelectionTools || InSource || page is not {ReadOnly:false} || picking!=null ||
            selection==null && box.SelectionStart==box.SelectionEnd)return;
        var tools=Row();tools.Spacing=1;
        foreach(var (glyph,key,flag) in new[]{("B","bold",StyleFlags.Bold),("I","italic",StyleFlags.Italic),
            ("U","underline",StyleFlags.Underline),("S","strike",StyleFlags.Strike),("A","highlight",StyleFlags.Highlight)})
        {
            var button=ActionButton(glyph,()=>{DismissSelectionTools();Format(flag);UpdateFormatIndicators();});
            button.Focusable=false;button.Width=31;button.Padding=new Thickness(2);
            button.HorizontalContentAlignment=HorizontalAlignment.Center;
            button.FontWeight=key=="bold"?FontWeight.Bold:FontWeight.Normal;
            button.FontStyle=key=="italic"?FontStyle.Italic:FontStyle.Normal;
            if(key is "underline" or "strike" or "highlight")
            {
                var text=Label(glyph);
                if(key=="highlight")button.Content=new Border{BorderBrush=Brush.Parse("#D9A833"),BorderThickness=new Thickness(0,0,0,3),Child=text};
                else {text.TextDecorations=key=="underline"?TextDecorations.Underline:TextDecorations.Strikethrough;button.Content=text;}
            }
            Avalonia.Automation.AutomationProperties.SetName(button,t[key]);ToolTip.SetTip(button,t[key]);
            tools.Children.Add(button);
        }
        selectionTools=new Border{Name="SelectionTools",Background=Paper,BorderBrush=Rule,BorderThickness=new Thickness(1),
            Padding=new Thickness(3),CornerRadius=new CornerRadius(7),Child=tools};
        linkLayer.Children.Add(selectionTools);
        Canvas.SetLeft(selectionTools,Math.Clamp(at.X-82,0,Math.Max(0,linkLayer.Bounds.Width-175)));
        Canvas.SetTop(selectionTools,Math.Clamp(at.Y>94?at.Y-62:at.Y+18,0,Math.Max(0,linkLayer.Bounds.Height-45)));
    }
    private void ClearRange()
    {
        DismissSelectionTools();
        if(selection==null)return;
        selection=null;
        foreach(var box in fields)if(box.SelectionEnd!=box.SelectionStart)box.SelectionStart=box.SelectionEnd;
    }
    private void SelectRange(Range09 range)
    {
        ClearRange();
        selection=range;
        for(int i=range.First;i<=range.Last;i++)
        {
            var box=fields[i];
            box.SelectionStart=i==range.First?range.Start:0;
            box.SelectionEnd=i==range.Last?range.End:box.Text?.Length??0;
        }
    }
    private void AttachSelection(TextBox box,int i,int stamp)
    {
        int Hit(PointerEventArgs args,int row)
        {
            var pres=fields[row].GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
            if(pres==null)return 0;
            return Math.Clamp(pres.TextLayout.HitTestPoint(args.GetPosition(pres)).TextPosition,0,fields[row].Text?.Length??0);
        }
        box.AddHandler(PointerPressedEvent,(_,e)=>{
            if(stamp!=generation)return;
            if(!e.GetCurrentPoint(box).Properties.IsLeftButtonPressed){if(e.GetCurrentPoint(box).Properties.IsRightButtonPressed)ClearRange();return;}
            ClearRange();dragAnchor=(i,Hit(e,i));
        },RoutingStrategies.Tunnel);
        box.AddHandler(PointerMovedEvent,(_,e)=>{
            if(stamp!=generation || dragAnchor is not {} a || a.I!=i || !e.GetCurrentPoint(box).Properties.IsLeftButtonPressed)return;
            var j=i;
            while(j>0 && e.GetPosition(fields[j]).Y<0 && DocumentCommands.Convertible(page!.Blocks[j-1]))j--;
            while(j<fields.Count-1 && e.GetPosition(fields[j]).Y>fields[j].Bounds.Height && DocumentCommands.Convertible(page!.Blocks[j+1]))j++;
            if(j==i && selection==null)return;
            e.Handled=true;
            var offset=Hit(e,j);
            SelectRange(j<i||j==i&&offset<a.Offset?new(j,offset,i,a.Offset):new(i,a.Offset,j,offset));
            fields[j].BringIntoView();
        },RoutingStrategies.Tunnel);
        box.AddHandler(PointerReleasedEvent,(_,e)=>{
            dragAnchor=null;
            if(stamp==generation && prefs.SelectionTools && e.InitialPressMouseButton==MouseButton.Left)
                ShowSelectionTools(box,e.GetPosition(linkLayer));
        },RoutingStrategies.Bubble,true);
        box.KeyDown+=(_,_)=>{if(stamp==generation)DismissSelectionTools();};
        box.LostFocus+=(_,_)=>{if(stamp==generation)DismissSelectionTools();};
        box.LostFocus+=(_,_)=>{if(stamp==generation && selection!=null)dragAnchor=null;};
    }
    private void RangeKeys(KeyEventArgs e)
    {
        if(page==null || !fields.Any(x=>x.IsFocused))return;
        if(e.KeyModifiers==PrimaryModifier && e.Key==Key.A && DocumentCommands.Convertible(page.Blocks[activeBlock]))
        {
            e.Handled=true;SelectRange(new(0,0,fields.Count-1,page.Blocks[^1].Text.Length));return;
        }
        if(selection is not {} r)return;
        bool ctrl=e.KeyModifiers==PrimaryModifier;
        if(ctrl && e.Key is Key.C or Key.X or Key.V)
        { e.Handled=true;ClipRange(r,e.Key);return; }
        if(e.Key is Key.Back or Key.Delete or Key.Enter)
        {e.Handled=true;Guard(()=>ReplaceRange(e.Key==Key.Enter?"\n":""));return;}
        if(e.Key is Key.Escape or Key.Left or Key.Right or Key.Down or Key.Up)
        {
            e.Handled=true;ClearRange();
            if(e.Key is Key.Right or Key.Down)FocusField(r.Last,r.End);else FocusField(r.First,r.Start);
        }
    }
    private async void ClipRange(Range09 r,Key key)
    {
        var before=page;
        try
        {
            string? paste="";
            if(key==Key.V)paste=await Clipboard!.TryGetTextAsync();
            else await Clipboard!.SetTextAsync(string.Join(Environment.NewLine,r.Slice(page!).Select(b=>b.Text)));
            if(key!=Key.C && before==page && selection==r && paste!=null)ReplaceRange(paste);
        }catch(Exception ex){Error(ex.Message);}
    }
    private void ReplaceRange(string text)
    {
        if(page is not {ReadOnly:false} || selection is not {} r)return;
        var next=r.Replace(page,text);
        var parts=text.ReplaceLineEndings("\n").Split('\n');
        Changed(next);ShowEditor(r.First+parts.Length-1,(parts.Length==1?r.Start:0)+parts[^1].Length);
    }
    private void RangeFormat(StyleFlags flag)
    {
        if(selection is not {} r || page is not {ReadOnly:false})return;
        var blocks=page.Blocks.ToArray();
        for(int i=r.First;i<=r.Last;i++){
            if(!DocumentCommands.Convertible(blocks[i]))continue;
            int start=i==r.First?r.Start:0,end=i==r.Last?r.End:blocks[i].Text.Length;
            if(end<=start)continue;
            blocks[i]=blocks[i].Toggle(start,end,flag);ApplySpans(fields[i],blocks[i]);
        }
        Changed(page with {Blocks=blocks});
    }
    private void BlockSelection(int index)
    {
        if(page is not {ReadOnly:false})return;
        var verbs=Choices([L("Yukarı taşı","Move up"),L("Aşağı taşı","Move down"),t["duplicate"],t["remove"],t["copy"]]);
        var list=new StackPanel {Children={verbs}};
        var checks=page.Blocks.Select((b,i)=>new CheckBox{Content=$"{i+1}   {t[b.Kind]}   {(b.Kind==BlockTypes.Query?"":b.Text.ReplaceLineEndings(" ").Trim().TakeText(32))}",
            IsChecked=selection is {} r?i>=r.First&&i<=r.Last:i==index}).ToArray();
        foreach(var c in checks)list.Children.Add(c);
        Form(L("Blokları seç","Select blocks"),list,()=>{
            var items=page.Blocks.ToList();var chosen=items.Where((_,i)=>checks[i].IsChecked==true).ToList();
            if(chosen.Count==0)return false;
            int action=verbs.SelectedIndex;
            if(action==4){CopyAddress(string.Join(Environment.NewLine,chosen.Select(x=>x.Text)));return true;}
            if(action==3)items.RemoveAll(chosen.Contains);
            else if(action==2)items.InsertRange(items.IndexOf(chosen[^1])+1,chosen.Select(b=>b with {Id=Guid.NewGuid()}));
            else foreach(var b in action==0?chosen:chosen.AsEnumerable().Reverse()){
                int i=items.IndexOf(b),j=i+(action==0?-1:1);
                if(j>=0&&j<items.Count&&!chosen.Contains(items[j]))(items[i],items[j])=(items[j],items[i]);
            }
            if(items.Count==0)items.Add(Block.New());
            Changed(page with {Blocks=items});ShowEditor();return true;
        });
    }
}
internal static class ShortText
{
    public static string TakeText(this string text,int max)=>text.Length<=max?text:string.Concat(text.AsSpan(0,max),"…");
}
