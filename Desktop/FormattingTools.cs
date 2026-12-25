using Avalonia.Input;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private int activeBlock;
    private readonly Dictionary<Guid,History> histories=[];
    private History CurrentHistory
    {
        get
        {
            if (!histories.TryGetValue(page!.Id,out var entry)) histories[page.Id]=entry=new History();
            return entry;
        }
    }
    private Button undo=new(),redo=new(),stylePicker=new();
    private void CurrentStyle()
    {
        if(InSource || page==null || activeBlock<0 || activeBlock>=page.Blocks.Count)return;
        var block=page.Blocks[activeBlock];
        var kind=block.Kind;
        var name=titleWasActive?L("Başlık","Title"):kind==BlockTypes.Heading?"H"+(block.Layout?.Level??1):kind==BlockTypes.Sheet?L("Tablo","Sheet"):
            block.Layout?.Fence!=null?L("Kod","Code"):DocumentCommands.Convertible(block)?t[kind]:"—";
        stylePicker.Content=Label(name+"  ⌄",12,Ink);
        stylePicker.IsEnabled=!titleWasActive && DocumentCommands.Convertible(block);
    }

    private void SetUndoState()
    {
        undo.IsEnabled=lastTree!=null || CurrentHistory.CanUndo;
        redo.IsEnabled=CurrentHistory.CanRedo;
        foreach(var button in new[]{undo,redo})
        {
            button.Resources["ButtonBackgroundDisabled"]=Brushes.Transparent;
            button.Resources["ButtonBorderBrushDisabled"]=Brushes.Transparent;
            button.Opacity=button.IsEnabled?1:.45;
        }
    }

    private void Step(bool forward)
    {
        if (page is not { ReadOnly:false }) return;
        if(!forward && lastTree!=null){Guard(UndoTree);return;}
        var history=CurrentHistory;
        var prior=history.Step(page,forward);
        if (prior==page) { SetUndoState(); return; }
        if (prior.Parent!=page.Parent)
        {
            try
            {
                page=work!.Save(prior);
                autosave.Stop();
                dirty=false;
                status.Text=t["saved"];
            }
            catch(Exception ex)
            {
                history.Step(prior,!forward);
                Error(ex.Message);
                return;
            }
            folded.Clear();
            Draw();
            return;
        }
        var titleChanged=prior.Title!=page.Title;
        var index=Math.Clamp(activeBlock,0,prior.Blocks.Count-1);
        inlineChanged|=page.Blocks.Concat(prior.Blocks).Any(x=>x.References.Count>0);
        Changed(prior,record:false);
        ShowEditor(titleChanged ? -1 : index);
        if (titleChanged) { titleBox.Focus(); titleBox.CaretIndex=prior.Title.Length; }
    }

    private void Format(StyleFlags flag)
    {
        if (InSource || page is not { ReadOnly:false } || activeBlock<0 || activeBlock>=fields.Count || titleWasActive) return;
        if(selection!=null){RangeFormat(flag);return;}
        var box=fields[activeBlock];
        if (page.Blocks[activeBlock].Kind is BlockTypes.Markdown or BlockTypes.File or BlockTypes.Sheet or BlockTypes.Reference or BlockTypes.Query) return;
        var blocks=page.Blocks.ToArray();
        if (blocks[activeBlock].Text.Length==0) { box.Focus(); return; }
        var start=Math.Min(box.SelectionStart,box.SelectionEnd);
        var end=Math.Max(box.SelectionStart,box.SelectionEnd);
        blocks[activeBlock]=blocks[activeBlock].Toggle(start,end,flag);
        Changed(page with { Blocks=blocks });
        ApplySpans(box,blocks[activeBlock]);
        box.Focus();
    }

    private static void ApplySpans(TextBox box,Block block) =>
        box.GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault()?.ApplyStyles(block.Spans);

    private void EditorKeys(object? sender,KeyEventArgs e)
    {
        if(lastTree!=null && e.Key==Key.Z && e.KeyModifiers==PrimaryModifier && !search.IsFocused)
        {e.Handled=true;Guard(UndoTree);return;}
        if (search.IsFocused || inspector.IsKeyboardFocusWithin || page==null || page.ReadOnly) return;
        if (e.KeyModifiers==PrimaryModifier)
        {
            switch (e.Key)
            {
                case Key.Z: Step(false); break;
                case Key.Y: Step(true); break;
                case Key.B: Format(StyleFlags.Bold); break;
                case Key.I: Format(StyleFlags.Italic); break;
                case Key.U: Format(StyleFlags.Underline); break;
                default: return;
            }
        }
        else if (e.KeyModifiers==(PrimaryModifier|KeyModifiers.Shift) && e.Key==Key.Z) Step(true);
        else return;
        e.Handled=true;
    }

    private readonly Dictionary<StyleFlags,Button> formatButtons=[];

    private void UpdateFormatIndicators()
    {
        CurrentStyle();
        if (formatButtons.Count==0) return;
        StyleFlags active=StyleFlags.None;
        if (page!=null && activeBlock>=0 && activeBlock<page.Blocks.Count && activeBlock<fields.Count && !titleWasActive)
        {
            var b=page.Blocks[activeBlock];
            var box=fields[activeBlock];
            int pos=Math.Min(box.SelectionStart,box.SelectionEnd);
            if (b.Text.Length>0)
            {
                int probe=Math.Clamp(pos==b.Text.Length ? pos-1 : pos,0,b.Text.Length-1);
                active=b.Spans.FirstOrDefault(s=>s.Start<=probe && s.End>probe)?.Style ?? StyleFlags.None;
            }
        }
        foreach (var (flag,btn) in formatButtons)
            btn.Background=active.HasFlag(flag) ? Tint : Brushes.Transparent;
    }

    private void AddFormatButtons(Panel tools)
    {
        formatButtons.Clear();
        undo=ActionButton(HostShortcutLabel(t["undo"]),()=>Step(false),"undo",true);
        redo=ActionButton(HostShortcutLabel(t["redo"]),()=>Step(true),"redo",true);
        tools.Children.Add(undo);
        tools.Children.Add(redo);
        if(InSource){SetUndoState();return;}
        var convert=stylePicker=ActionButton(t["convertTo"],()=>{},"expanded",true);
        convert.Width=86;convert.Resources["ButtonBackgroundDisabled"]=Brushes.Transparent;
        Menu(convert,BlockTypes.All.Where(k=>DocumentCommands.Convertible(Block.New(k))).Select(k=>(t[k],(Action)(()=>Guard(()=>ConvertBlock(activeBlock,k))))).ToArray());
        if(convert.Flyout is MenuFlyout styles)
            foreach(var level in Enumerable.Range(1,6))styles.Items.Add(CommandItem("H"+level,()=>Heading(activeBlock,level)));
        tools.Children.Add(convert);
        var paraButton=ActionButton("¶",()=>{});
        Menu(paraButton,ParagraphMenu());
        tools.Children.Add(paraButton);
        tools.Children.Add(ActionButton(L("İç bağlantı ekle","Insert internal link")+" · "+KeyFor("link"),AddNoteLink,"linked",true));
        SetUndoState();
        foreach (var (key,symbol,style) in new[]{
            ("bold","B",StyleFlags.Bold),("italic","I",StyleFlags.Italic),("underline","U",StyleFlags.Underline),
            ("strike","S",StyleFlags.Strike),("highlight","A",StyleFlags.Highlight)})
        {
            var button=ActionButton(HostShortcutLabel(t[key]),()=>{ Format(style); UpdateFormatIndicators(); });
            button.Width=32;
            button.HorizontalContentAlignment=HorizontalAlignment.Center;
            button.Padding=new Thickness(0);
            var glyph=Label(symbol,16,Ink,style==StyleFlags.Bold);
            if (style==StyleFlags.Italic) glyph.FontStyle=FontStyle.Italic;
            if (style==StyleFlags.Underline) glyph.TextDecorations=TextDecorations.Underline;
            if (style==StyleFlags.Strike) glyph.TextDecorations=TextDecorations.Strikethrough;
            if (style==StyleFlags.Highlight)
            {
                var bar=new Border { Height=3, Width=14, CornerRadius=new CornerRadius(1.5), Background=Brush.Parse("#D9A833"), HorizontalAlignment=HorizontalAlignment.Center };
                button.Content=new StackPanel { Spacing=0, HorizontalAlignment=HorizontalAlignment.Center, Children={ glyph, bar } };
            }
            else button.Content=glyph;
            ToolTip.SetTip(button,HostShortcutLabel(t[key]));
            formatButtons[style]=button;
            tools.Children.Add(button);
        }
        UpdateFormatIndicators();
    }
}
