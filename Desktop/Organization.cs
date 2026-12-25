namespace Atrament;

internal sealed partial class Shell
{
    private bool focusMode;

    private void ChooseWorld()
    {
        if (!Flush() || work==null) return;
        var worlds=work.Worlds();
        var choice=Choices(worlds.Select(x=>x.Name==""?t["primary"]:x.Name),worlds.FindIndex(x=>x.Id==work.Space));
        var name=Box();
        Form(t["worlds"],new StackPanel {Children={Input("worlds",choice),Input("createWorld",name)}},()=>
        {
            var id=string.IsNullOrWhiteSpace(name.Text) ? worlds[choice.SelectedIndex].Id : work.CreateWorld(name.Text);
            if(id==work.Space) return true;
            if(!ClosePanes())return false;
            SaveSession();
            work.SwitchWorld(id);
            ResetViews();
            SelectInitial();
            LoadSession();
            if (page==null && !string.IsNullOrWhiteSpace(name.Text)) page=work.Save(Page.New());
            Draw(); Remember();
            return true;
        });
    }

    private void ResetViews()
    {
        ResetMap();
        tabs.Clear();histories.Clear();folded.Clear();
        focusMode=false;asOf=null;
        view=View.Pages;page=null;
    }

    private void LayoutDialog()
    {
        if (!Flush() || work==null) return;
        var layouts=work.Layouts();
        var choice=Choices(layouts.Keys.Prepend(t["saveNew"]));
        var name=Box();
        var label=Input("name",name);
        choice.SelectionChanged+=(_,_)=>label.IsVisible=choice.SelectedIndex==0;
        Form(t["layouts"],new StackPanel {Children={choice,label}},()=>
        {
            if (choice.SelectedIndex<=0)
            {
                if (string.IsNullOrWhiteSpace(name.Text)) return false;
                work.SaveLayout(name.Text,new(tabs.Keys.ToArray(),page?.Id,sidebarWidth,collapsed,inspectorOpen,focusMode,folded.ToArray()));
            }
            else
            {
                var state=layouts[(string)choice.SelectedItem!];
                var pages=work.List().ToDictionary(x=>x.Id);
                ResetMap();
                tabs.Clear(); folded.Clear(); view=View.Pages;
                foreach(var id in state.Tabs) if (pages.TryGetValue(id,out var item)) tabs[id]=item.Title;
                var current=state.Active.HasValue && pages.ContainsKey(state.Active.Value) ? state.Active.Value : tabs.Keys.FirstOrDefault();
                page=current==Guid.Empty ? null : work.Load(current);
                folded.UnionWith(state.Folded);
                sidebarWidth=Math.Clamp(state.Width,216,360);
                collapsed=state.Collapsed;
                inspectorOpen=state.Inspector;
                focusMode=state.Focus && page!=null;
                Draw();
            }
            return true;
        });
    }

    private void ToggleFocus()
    {
        if (!Flush() || page==null) return;
        focusMode=!focusMode; Draw();
    }

    private void DesignDialog()
    {
        if (!Flush() || page is not {ReadOnly:false}) return;
        var design=page.Info.Design??new();
        var basis=PageChoice(work!.Index().Entries.Values.Where(x=>x.Id!=page.Id),design.Base);
        var fonts=FontManager.Current.SystemFonts.Select(f=>f.Name).Distinct().Order().ToList();
        if (design.Font!="" && !fonts.Contains(design.Font)) fonts.Add(design.Font);
        var font=Choices(fonts.Prepend(t["defaultFont"]),fonts.IndexOf(design.Font)+1);
        var size=Box(design.Size);var width=Box(design.Width);
        var alphabet=Box(design.Alphabet);var script=Box(design.Script);
        var rtl=new CheckBox {Content=t["rtl"],IsChecked=design.Rtl};
        var track=new CheckBox {Content=t["track"],IsChecked=design.Track};
        var panel=new StackPanel {Children={Input("basis",basis.Box),Input("font",font),Pair(Input("fontSize",size),Input("width",width)),
            Input("script",script),Input("alphabet",alphabet),rtl,track}};
        Form(t["design"],panel,()=>
        {
            var next=new PageDesign(basis.Selected(),font.SelectedIndex<=0?"":(string)font.SelectedItem!,
                Int(size),Int(width),rtl.IsChecked==true,alphabet.Text??"",track.IsChecked==true,script.Text??"",design.Header,design.Footer,design.PaperSize);
            SaveInfo(page.Info with {Design=next});ShowEditor();return true;
        });
    }

    private Control Glyphs(PageDesign design)
    {
        var row=new WrapPanel();
        var sequence=System.Globalization.StringInfo.GetTextElementEnumerator(design.Alphabet);
        var seen=new HashSet<string>();
        while(sequence.MoveNext())
        {
            var glyph=sequence.GetTextElement();
            if (string.IsNullOrWhiteSpace(glyph) || !seen.Add(glyph)) continue;
            var button=ActionButton(glyph,()=>
            {
                if (activeBlock<0 || activeBlock>=fields.Count || fields[activeBlock].IsReadOnly || page!.Blocks[activeBlock].Kind is BlockTypes.File or BlockTypes.Sheet) return;
                var field=fields[activeBlock];
                field.Focus();
                field.SelectedText=glyph;
            });
            button.Focusable=false;
            if (design.Font.Length>0) button.FontFamily=new FontFamily(design.Font);
            row.Children.Add(button);
        }
        return new Expander {Header=design.Script=="" ? t["alphabet"] : design.Script,Content=row};
    }

    private async void ReviewDialog()
    {
        if (!Flush() || page is not {ReadOnly:false} current) return;
        try
        {
            var window=new Window {Title=t["documentReview"],Width=730,Height=670,MinWidth=570,MinHeight=440,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paper,RequestedThemeVariant=RequestedThemeVariant};
            var versions=work!.Documents(current.Id);
            var others=work.List().Where(x=>x.Id!=current.Id).ToList();
            var choices=Choices(versions.Select(v=>$"#{v.Snapshot.Revision}  ·  {v.Recorded.ToLocalTime():g}")
                .Concat(others.Select(x=>DisplayName(x.Title))).ToList(),versions.Count+others.Count==0?-1:0);
            var diffBlock=new TextBlock {TextWrapping=TextWrapping.Wrap,FontSize=14,Foreground=Ink,LineHeight=22};
            var diffScroll=new Border {Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),
                Padding=new Thickness(12),Height=200,Child=new ScrollViewer {Content=diffBlock}};
            var restore=ActionButton(t["restore"],()=>
            {
                var old=versions[choices.SelectedIndex].Snapshot;
                Changed(current with {Title=old.Title,Blocks=old.Blocks});
                if (Flush()) {window.Close();ShowEditor();}
            });
            void Compare()
            {
                int i=choices.SelectedIndex;
                restore.IsEnabled=i>=0 && i<versions.Count;
                diffBlock.Inlines=new Avalonia.Controls.Documents.InlineCollection();
                if(i<0){diffBlock.Inlines.Add(new Avalonia.Controls.Documents.Run(t["noHistory"]){Foreground=Muted});return;}
                var other=i<versions.Count?versions[i].Snapshot:work.Load(others[i-versions.Count].Id);
                var tokens=WordDiff.Compare(WordDiff.PageText(other),WordDiff.PageText(current));
                if(tokens.All(x=>x.Kind==DiffKind.Equal))
                {
                    diffBlock.Inlines.Add(new Avalonia.Controls.Documents.Run(L("Değişiklik yok.","No differences.")){Foreground=Muted});
                    return;
                }
                var addBg=Brush.Parse(dark?"#264E38":"#D1FAE5");
                var delBg=Brush.Parse(dark?"#5A272B":"#FEE2E2");
                foreach(var tok in tokens)
                {
                    var run=new Avalonia.Controls.Documents.Run(tok.Text);
                    if(tok.Kind==DiffKind.Added){run.Background=addBg;run.Foreground=Ink;}
                    else if(tok.Kind==DiffKind.Removed){run.Background=delBg;run.Foreground=Muted;run.TextDecorations=TextDecorations.Strikethrough;}
                    diffBlock.Inlines.Add(run);
                }
            }
            choices.SelectionChanged+=(_,_)=>Compare();Compare();
            var notes=new StackPanel {Spacing=6};
            void RefreshNotes()
            {
                notes.Children.Clear();
                foreach (var note in work.Notes(current.Id))
                {
                    var toggle=new CheckBox {IsChecked=note.Resolved,Content=t["resolved"]};
                    toggle.IsCheckedChanged+=(_,_)=>Guard(()=>work.ResolveNote(note.Id,toggle.IsChecked==true));
                    var text=Label((note.Block==null?"":"“"+note.Quote+"”  ")+note.Note);
                    text.TextWrapping=TextWrapping.Wrap;
                    notes.Children.Add(GridOf("*,Auto","Auto",(text,0,0),(toggle,1,0)));
                }
            }
            RefreshNotes();
            var target=Choices(current.Blocks.Select((b,i)=>$"{i+1} · {b.Text[..Math.Min(65,b.Text.Length)]}").Prepend(t["wholePage"]));
            var quote=Box(); quote.PlaceholderText=t["quoteHint"];
            if (activeBlock>=0 && activeBlock<fields.Count && fields[activeBlock].SelectedText is {Length:>0} selection)
            {
                target.SelectedIndex=activeBlock+1;quote.Text=selection;
            }
            var comment=Box();comment.PlaceholderText=t["comment"];
            var add=ActionButton(t["addComment"],()=>
            {
                var block=target.SelectedIndex<=0 ? null:current.Blocks[target.SelectedIndex-1];
                if (string.IsNullOrWhiteSpace(comment.Text) || (block!=null && !block.Text.Contains(quote.Text??"")))
                { comment.PlaceholderText=t["quoteHint"];return; }
                work.Comment(current.Id,block?.Id,block==null?"":quote.Text??"",comment.Text);
                comment.Text="";RefreshNotes();
            });
            var panel=new StackPanel {Margin=new Thickness(18),Spacing=9,Children={Label(t["compare"],16,Ink,true),
                GridOf("*,Auto","Auto",(choices,0,0),(restore,1,0)),diffScroll,Label(t["comment"],16,Ink,true),
                target,quote,GridOf("*,Auto","Auto",(comment,0,0),(add,1,0)),notes}};
            window.Content=new ScrollViewer {Content=panel};
            await window.ShowDialog(this);
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
