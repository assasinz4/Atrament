using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private TextBox titleBox = new();
    private readonly List<TextBox> fields = [];
    private int generation;
    private bool inlineChanged,titleWasActive;
    private Guid? displayed;

    private void Counts()
    {
        if (page==null) { stats.Text=""; return; }
        var count=page.Blocks.Where(b=>b.Kind is not (BlockTypes.Sheet or BlockTypes.File or BlockTypes.Query))
            .Sum(b=>b.Text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length);
        stats.Text=$"{count:N0} {t["words"]}    ·    {page.Blocks.Count:N0} {t["blocks"]}";
    }

    private void ShowEditor(int focus=-1,int caret=0)
    {
        if(pendingEditorView?.Page!=page?.Id)pendingEditorView=null;
        if(page!=null)page=MarkdownDocument.Expand(page);
        if(sourcePage!=page?.Id)sourcePage=null;
        HideLinks();
        selection=null;dragAnchor=null;
        Visit(CurrentTab);
        var token=++restoreToken;
        visibleIds=page?.Blocks.Select(b=>b.Id).ToArray()??[];
        var stamp=++generation;
        var priorOffset=page!=null && displayed==page.Id ? lastScroll?.Offset??default : default;
        if(displayed!=page?.Id)titleWasActive=false;
        displayed=page?.Id;
        checking?.Cancel();
        activeBlock=focus>=0 ? focus : 0;
        fields.Clear();
        grids.Clear();tables.Clear();
        watched.Clear();
        inspectorButton.IsVisible=!MapActive;
        studioHost.Content=StudioMenu();
        arrangeSidebar?.Invoke();
        UpdateTabs();
        DrawInspector();
        arrangeSidebar?.Invoke();
        Counts();
        if (page==null)
        {
            if(MapActive)
            {
                lastScroll=null;
                findPanel.IsVisible=false;
                ShowMapTab();
                return;
            }
            var empty=Label(t["empty"],16,Muted);
            empty.HorizontalAlignment=HorizontalAlignment.Center;
            lastScroll=null;
            editor.Content=empty;
            return;
        }
        var design=page.Info.Design??new();
        var stack=new StackPanel { MaxWidth=design.Width,Margin=new Thickness(Design.ReadingMargin,focusMode?30:21,Design.ReadingMargin,80),Spacing=3 };
        var actions=Row();
        if (page.Trashed)
        {
            actions.Children.Add(ActionButton(t["restore"],()=>Trash(false),"pages",primary:true));
            actions.Children.Add(ActionButton(L("Kalıcı sil","Delete permanently"),()=>Guard(()=>PurgeCurrentPage()),"trash"));
        }
        else if(page.Locked) actions.Children.Add(ActionButton(t["unlockPage"],ProtectPage,"linked"));
        else
        {
            var star=ActionButton(t[page.Starred ? "unstar" : "star"],()=>
            {
                if (!Flush()) return;
                page=work!.Save(page with { Starred=!page.Starred });
                if (view==View.Favorites && !page.Starred) SelectView(view);
                else { RefreshList(); ShowEditor(); }
            },"favorites",true);
            if (page.Starred) star.Background=Tint;
            actions.Children.Add(star);
            actions.Children.Add(ActionButton(t["delete"],()=>Trash(true),"trash",true));
        }
        var tools=Row();tools.Spacing=0;
        if (!page.ReadOnly)
        {
            AddFormatButtons(tools);
            tools.Children.Add(new Border { Width=1,Height=18,Margin=new Thickness(5,0),Background=Rule });
            var insertCommands=new List<(string,Action)>();
            bool compactInsert=Design.Kind is InterfaceKind.Windows or InterfaceKind.Mac or InterfaceKind.Gnome;
            foreach (var kind in BlockTypes.All)
            {
                if(kind==BlockTypes.Markdown){
                    var toggle=ActionButton((InSource?L("Biçimli metin","Formatted text"):L("Markdown kaynağı","Markdown source"))+" · "+KeyFor("markdown"),ToggleMarkdown,kind,true);
                    toggle.Name="MarkdownSource";
                    if(InSource)toggle.Background=Tint;
                    tools.Children.Add(toggle);continue;
                }
                if(InSource || kind==BlockTypes.Sheet && !Enabled(Modules.Sheets)) continue;
                Action insert=kind==BlockTypes.File?()=>AddFile(false):()=>Insert(Block.New(kind),page.Blocks.Count);
                if(compactInsert)insertCommands.Add((t[kind],()=>Guard(insert)));
                else tools.Children.Add(ActionButton(t[kind],insert,kind,true));
            }
            if(insertCommands.Count>0)
            {
                var addBlock=ActionButton(L("Blok ekle","Insert block"),()=>{},"plus",true);
                Menu(addBlock,insertCommands.ToArray());
                tools.Children.Add(addBlock);
            }
            var arrange=ActionButton(t["organize"],()=>{},"more",true);
            Menu(arrange,(t["child"],()=>Guard(()=>NewPage(page.Id))),(t["move"],MovePage),(t["importOffice"],()=>AddFile(true)),
                (t["saveTemplate"],SaveAsTemplate),(t["template"],FromTemplate),(t["lockPage"],ProtectPage),(t["exportOffice"],ExportOffice),(L("Derin bağlantıyı kopyala (atrament://)","Copy deep link (atrament://)"),CopyDeepLink),(t["design"],DesignDialog),(t["documentReview"],ReviewDialog),(t["focus"],ToggleFocus));
            actions.Children.Insert(0,arrange);
        }
        if (focusMode) stack.Children.Add(ActionButton(t["leaveFocus"],ToggleFocus));
        if (!page.ReadOnly && design.Alphabet.Length>0) stack.Children.Add(Glyphs(design));
        if (focusMode) stack.Children.Add(new Border { Background=Rule,Height=1,Margin=new Thickness(0,2,0,14) });
        titleBox=Field(page.Title,t["title"],Design.TitleSize,true);
        titleBox.FontWeight=FontWeight.SemiBold;
        titleBox.GotFocus+=(_,_)=>{if(stamp==generation){titleWasActive=true;CurrentStyle();}};
        titleBox.PropertyChanged += (_,e)=>
        {
            if (stamp==generation && e.Property==TextBox.TextProperty)
                Changed(page with { Title=titleBox.Text??"" },page.Id);
        };
        titleBox.KeyDown += (_,e)=>
        {
            if (e.Key==Key.Enter && fields.Count>0) { fields[0].Focus(); e.Handled=true; }
        };
        stack.Children.Add(titleBox);
        for (var i=0;i<page.Blocks.Count;i++)
        {
            stack.Children.Add(BlockRow(i,stamp));
            if (page.Blocks[i].Kind!=BlockTypes.Sheet || page.ReadOnly) continue;
            var index=i;
            var space=new Border { Name="AfterSheet",Height=32,Background=Brushes.Transparent,Cursor=new Cursor(StandardCursorType.Ibeam) };
            space.PointerPressed+=(_,e)=>
            {
                if(stamp!=generation || !e.GetCurrentPoint(space).Properties.IsLeftButtonPressed) return;
                e.Handled=true;
                AfterTable(index);
            };
            stack.Children.Add(space);
        }
        RefreshSheets();
        CheckSources();
        if (!page.ReadOnly)
        {
            stack.Children.Add(new WritingSpace(()=>
            {
                if(stamp!=generation || page is not {ReadOnly:false})return;
                if(HasBlankEnd(page) && string.IsNullOrEmpty(fields[^1].Text)) FocusField(fields.Count-1);
                else Insert(Block.New(),page.Blocks.Count);
            }));
        }
        var scroll=WritingScroll(stack,stack);
        scroll.Name="DocumentScroll";
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        lastScroll=scroll;
        Control surface;
        if(focusMode) surface=scroll;
        else
        {
            var toolbar=DocumentCommandsBar(tools,actions,design.Width);
            surface=GridOf("*","Auto,*",(toolbar,0,0),(scroll,0,1));
        }
        findInput=null;findPanel.Child=null;
        findPanel=new Border {Background=Side,IsVisible=false,Padding=new Thickness(10,4)};
        linkLayer=new Canvas {ClipToBounds=true};
        scroll.ScrollChanged+=(_,_)=>{if(generation==stamp && picking is {} pick)DrawLinks(pick);else DismissSelectionTools();};
        editor.Content=GridOf("*","Auto,*",(findPanel,0,0),(surface,0,1),(linkLayer,0,1));
        if(focus<0 && spots.TryGetValue(page.Id,out var spot))
        {
            Dispatcher.UIThread.Post(()=>
            {
                if(token!=restoreToken || generation!=stamp || page==null)return;
                var i=Array.IndexOf(visibleIds,spot.Block);
                editor.UpdateLayout();
                if(panes?.IsActive!=true && !search.IsFocused && !titleBox.IsFocused && !fields.Any(f=>f.IsFocused))
                {
                    if(spot.Block==Guid.Empty){titleBox.Focus();titleBox.CaretIndex=Math.Min(page.Title.Length,spot.Cursor);}
                    else if(i>=0)
                    {
                        FocusField(i,spot.Cursor);
                        if(grids.TryGetValue(spot.Block,out var g) && CellAt(spot.Cell,g.Sheet,out int r,out int c)) g.Cells[r,c].Focus();
                    }
                }
                scroll.Offset=new Vector(0,spot.Scroll);
            },DispatcherPriority.Loaded);
        }
        if(priorOffset.Y>0)
        {
            editor.UpdateLayout();
            scroll.Offset=priorOffset;
        }
        UpdateSpelling();
        if (focus>=0)
        {
            editor.UpdateLayout();
            FocusField(focus,caret);
            Dispatcher.UIThread.Post(()=>{if(stamp==generation) fields[focus].BringIntoView();},DispatcherPriority.Loaded);
        }
    }

    private TextBox Field(string value,string hint,double size,bool single=false)
    {
        var field=new TextBox
        {
            Text=value,PlaceholderText=hint,PlaceholderForeground=Muted,FontSize=size,Foreground=Ink,Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),Padding=new Thickness(7,6),IsReadOnly=page!.ReadOnly,
            AcceptsReturn=!single,TextWrapping=TextWrapping.Wrap,CornerRadius=new CornerRadius(4),IsUndoEnabled=false
        };
        if (page.Info.Design is { } design)
        {
            if (design.Font.Length>0 && FontManager.Current.SystemFonts.Any(f=>f.Name==design.Font))
                field.FontFamily=new FontFamily(design.Font);
            field.FontSize=size*design.Size/16d;
            if (design.Rtl) field.FlowDirection=FlowDirection.RightToLeft;
        }
        foreach (var key in new[]{"TextControlBackgroundFocused","TextControlBackgroundPointerOver",
            "TextControlBorderBrushFocused","TextControlBorderBrushPointerOver"})
            field.Resources[key]=Brushes.Transparent;
        return field;
    }

    private Control BlockRow(int index,int stamp)
    {
        var block=page!.Blocks[index];
        var box=Field(block.Kind==BlockTypes.Reference?LiveText(block):block.Text,"",BodySize(block));
        if(InSource && DocumentCommands.Convertible(block))return SourceRow(block,index,stamp);
        if(block.Layout?.Fence!=null)box.FontFamily=new FontFamily("Consolas");
        if(DocumentCommands.Convertible(block))
        {
            var style=block.Layout??new();
            box.Padding=new Thickness(7,3);
            box.MinHeight=27;
            box.TextAlignment=(TextAlignment)style.Align;
            box.Margin=new Thickness(style.Indent,block.Kind==BlockTypes.Heading?8:0,0,style.After);
            box.LineHeight=box.FontSize*style.Leading/100;
        }
        fields.Add(box);
        if (block.Kind==BlockTypes.Heading) box.FontWeight=FontWeight.SemiBold;
        box.GotFocus+=(_,_)=>{ if (stamp==generation){activeBlock=index;titleWasActive=false;UpdateFormatIndicators();} };
        void Update(Block next,bool text=false)
        {
            if (stamp!=generation) return;
            var blocks=page.Blocks.ToArray();
            blocks[index]=next;
            Changed(page with { Blocks=blocks },text ? next.Id : null);
        }
        box.PropertyChanged += (_,e)=>
        {
            if (stamp==generation && (e.Property==TextBox.CaretIndexProperty || e.Property==TextBox.SelectionStartProperty || e.Property==TextBox.SelectionEndProperty) && box.IsFocused)
                UpdateFormatIndicators();
            if (stamp==generation && e.Property==TextBox.TextProperty && block.Kind is not (BlockTypes.Reference or BlockTypes.Query))
            {
                if (!InSource && !page.ReadOnly && box.Text=="/" && block.Kind==BlockTypes.Paragraph && block.Layout?.Fence==null)
                {
                    Dispatcher.UIThread.Post(()=>{ if(stamp==generation && fields.ElementAtOrDefault(index)==box && box.Text=="/") OpenSlashMenu(box,index); },DispatcherPriority.Input);
                }
                var next=EditBody(page.Blocks[index],box.Text??"");
                inlineChanged|=page.Blocks[index].References.Count>0 || block.Kind==BlockTypes.Heading;
                Update(next,true);
                ApplySpans(box,next);
                if (box.GetVisualDescendants().OfType<TextMarks>().FirstOrDefault() is { } marks)
                {
                    marks.Links=next.References;
                    marks.Urls=next.Urls??[];
                    marks.Errors=[];
                    marks.LastChecked=null;
                    marks.InvalidateVisual();
                }
                UpdateSpelling();
            }
        };
        box.AddHandler(KeyDownEvent,(_,e)=>{if(stamp==generation) ParagraphKey(box,index,e);},Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Control lead=new Border();
        if(block.Kind==BlockTypes.Paragraph && block.Layout?.Marker is {Length:>0} marker)
            lead=MarkerLabel(marker,box);
        if (block.Kind==BlockTypes.Task)
        {
            var check=new CheckBox { IsChecked=block.Done,IsEnabled=!page.ReadOnly,VerticalAlignment=VerticalAlignment.Top };
            check.IsCheckedChanged += (_,_)=>Update(page.Blocks[index] with { Done=check.IsChecked==true });
            lead=check;
        }
        if (block.Kind==BlockTypes.Quote)
        {
            lead=new Border { Background=Accent,Width=3,Margin=new Thickness(6,4) };
            box.FontStyle=FontStyle.Italic;
        }
        Control body=box;
        if(block.Kind==BlockTypes.Query)body=ResultTable(block,box);
        else if(block.Kind==BlockTypes.Reference)
        {
            box.IsReadOnly=true;box.Foreground=Accent;
            var target=ToTarget(block.References.Single());
            lead=ActionButton(t["openLinked"],()=>Jump(target),"linked",true);
            box.ContextMenu=new ContextMenu {Items={CommandItem(t["openLinked"],()=>Jump(target)),CommandItem(t["mini"],()=>OpenPanes([target.Page],true,false,target))}};
        }
        else if (block.Kind==BlockTypes.Sheet)
        {
            body=SheetEditor(index,stamp);
        }
        else if (block.Kind==BlockTypes.File)
        {
            box.IsReadOnly=true;
            if (!IsImage(block)) lead=ActionButton(t["extract"],()=>SaveFile(block),"download",true);
            box.Foreground=Accent;
        }
        else if (EmbeddedViewSpec.Parse(block) is {} viewSpec)
        {
            body=RenderEmbeddedView(viewSpec,index);
        }
        else if (BlockTypes.IsCustom(block.Kind))
        {
            box.IsReadOnly=true;
            box.FontFamily=new FontFamily("Consolas");
            box.FontSize=12;
            var badge=Label($"Project Serein · {block.Kind}",11,Accent,true);
            badge.Margin=new Thickness(7,4,7,0);
            body=new Border
            {
                Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),
                Margin=new Thickness(0,4),Padding=new Thickness(4),
                Child=new StackPanel { Spacing=2, Children={ badge, box } }
            };
        }
        else
        {
            BindWritingHint(page,titleBox,box);
            RichPresenter.Attach(box,block);
            AttachSelection(box,index,stamp);
            AttachWiki(box,index,stamp);
            AttachMarkdown(box,index,stamp);
            if(!page.Trashed) AttachContext(box,index,stamp);
            if(block.Layout?.Fence!=null)
            {
                var lang=string.IsNullOrWhiteSpace(block.Layout.Fence)?"code":block.Layout.Fence;
                var copyCode=ActionButton(t["copy"],()=>CopyAddress(box.Text??""));
                copyCode.FontSize=11;copyCode.MinHeight=22;copyCode.Padding=new Thickness(8,2);
                var hdr=GridOf("*,Auto","Auto",(Label(lang,11,Accent,true),0,0),(copyCode,1,0));
                hdr.Margin=new Thickness(6,2,4,2);
                body=new Border
                {
                    Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),
                    Padding=new Thickness(6,4),Margin=new Thickness(0,4),
                    Child=new StackPanel { Spacing=2, Children={ hdr, box } }
                };
            }
        }
        var more=ActionButton(t["options"],()=>{},"more",true);
        more.IsVisible=!page.Trashed;
        more.VerticalAlignment=VerticalAlignment.Top;
        var commands=new List<(string,Action)>();
        if (block.Kind==BlockTypes.File && !page.ReadOnly)
        {
            var key=SourceMonitor.Key(work!,block);
            if(SourceMonitor.Lookup(key) is string path)
            {
                var indicator=Label("",12,Muted);
                ToolTip.SetTip(indicator,path);
                watched.Add((block,indicator,path));
                body=new StackPanel {Children={box,indicator}};
                commands.Add((t["refreshSource"],CheckSources));
                commands.Add((t["unwatch"],()=>Guard(()=>{SourceMonitor.Set(key,null);ShowEditor();})));
            }
            else commands.Add((t["watch"],()=>LinkFile(block,key)));
        }
        if(DocumentCommands.Convertible(block)&&!page.ReadOnly)
        {
            commands.Add((L("Markdown kaynağı","Markdown source"),()=>{activeBlock=index;ToggleMarkdown();}));
            commands.Add((L("Paragraf ve dipnot","Paragraph and footnote"),()=>ParagraphDialog(index)));
            commands.Add((L("Blokları seç","Select blocks"),()=>BlockSelection(index)));
        }
        if(block.Kind==BlockTypes.Reference && !page.ReadOnly)
            commands.Add((L("Kaynağı burada düzenle","Edit source here"),()=>EditSynced(index)));
        if(block.Kind==BlockTypes.File || DocumentCommands.Convertible(block))
            commands.Add((L("Tuval ve çizim","Canvas and ink"),()=>CanvasDialog(index)));
        if(block.Kind==BlockTypes.Sheet)commands.Add((L("Grafik oluştur","Create chart"),()=>SheetChart(index)));
        if(block.Kind==BlockTypes.File) FileActions(block,commands,ref body);
        commands.Add((L("Yer imi ekle","Bookmark block"),()=>PinDialog(index,false)));
        commands.Add((L("Hatırlatıcı ekle","Set reminder"),()=>PinDialog(index,true)));
        commands.Add((t["copyTarget"],()=>TakeTarget(block)));
        if(block.Kind==BlockTypes.Sheet) commands.Add((t["copyTable"],()=>CopyGrid(grids[block.Id].Sheet)));
        if(!page.ReadOnly)
        {
            commands.Add((t["extractPage"],()=>ExtractDialog(index)));
            if(DocumentCommands.Convertible(block))
                foreach(var k in BlockTypes.All.Where(k=>k!=block.Kind && DocumentCommands.Convertible(Block.New(k))))
                    commands.Add((t["convertTo"]+" · "+t[k],()=>ConvertBlock(index,k)));
            commands.Add((t["insertTarget"],()=>UseTarget(index,false)));
            commands.Add((t["insertLive"],()=>UseTarget(index,true)));
            if (index>0) commands.Add((t["up"],()=>Move(index,index-1)));
            if (index+1<page.Blocks.Count) commands.Add((t["down"],()=>Move(index,index+1)));
            commands.Add((t["duplicate"],()=>Insert(page.Blocks[index] with { Id=Guid.NewGuid() },index+1)));
            commands.Add((t["remove"],()=>
            {
                var blocks=page.Blocks.ToList();
                blocks.RemoveAt(index);
                if (blocks.Count==0) blocks.Add(Block.New());
                Changed(page with { Blocks=blocks });
                ShowEditor();
            }));
        }
        Menu(more,commands.Select(x=>(x.Item1,(Action)(()=>Guard(x.Item2)))).ToArray());
        if(block.Layout?.Canvas is {} sketch)
            body=new StackPanel {Children={body,ActionButton(L("Tuvali aç","Open canvas")+"  ·  "+sketch.Cards.Length+" ◇   "+sketch.Ink.Length+" ✎",()=>CanvasDialog(index))}};
        if(block.Layout?.Note is {Length:>0} foot)
            body=new StackPanel {Children={body,NoteLabel(index,foot)}};
        var row=GridOf("Auto,*,Auto","Auto",(lead,0,0),(body,1,0),(more,2,0));
        if(DocumentCommands.Convertible(block)){
            more.MinHeight=26;more.Padding=new Thickness(7,3);
            void Chrome()=>more.Opacity=row.IsPointerOver||more.IsKeyboardFocusWithin?1:0;
            row.PointerEntered+=(_,_)=>Chrome();row.PointerExited+=(_,_)=>Chrome();
            more.GotFocus+=(_,_)=>Chrome();more.LostFocus+=(_,_)=>Chrome();Chrome();
        }
        return row;
    }

    private void Move(int from,int to)
    {
        var blocks=page!.Blocks.ToList();
        (blocks[from],blocks[to])=(blocks[to],blocks[from]);
        Changed(page with { Blocks=blocks });
        ShowEditor(to);
    }

    private void Insert(Block block,int index)
    {
        var blocks=page!.Blocks.ToList();
        blocks.Insert(index,block);
        Changed(page with { Blocks=blocks });
        ShowEditor(index);
    }

    private void Trash(bool value,bool reviewed=false)
    {
        if (!Flush()) return;
        if (value && !reviewed)
        {
            var refs=work!.References().Where(x=>x.Value.Contains(page!.Id)).Select(x=>DisplayName(work.Load(x.Key).Title)).ToList();
            if (refs.Count>0)
            {
                var confirm=new CheckBox {Content=t["confirmTrash"]};
                var names=Label(string.Join("\n",refs),14,Ink);
                names.TextWrapping=TextWrapping.Wrap;
                Form(t["delete"],new StackPanel {Children={Label(t["references"],14,Accent,true),names,confirm}},()=>
                {
                    if(confirm.IsChecked!=true) return false;
                    Trash(true,true);return true;
                });
                return;
            }
        }
        page=work!.Save(page! with { Trashed=value });
        if (value) { tabs.Remove(page.Id); histories.Remove(page.Id); SelectView(view); }
        else { view=View.Pages; Draw(); }
    }
}
