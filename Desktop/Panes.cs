using Avalonia.Input;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private Window? panes;
    private Action? flushPanes;
    private bool ClosePanes()
    {
        panes?.Close();
        return panes==null;
    }

    private void SelectPanes(bool split,Guid first)
    {
        if(!Flush()) return;
        var order=new List<Guid>{first};
        var panel=new StackPanel {Children={Label(t["selectOrder"],13,Muted)}};
        foreach(var item in Sorted(work!.List()).OrderByDescending(x=>x.Id==first))
        {
            var check=new CheckBox {Content=DisplayName(item.Title),IsChecked=item.Id==first};
            check.IsCheckedChanged+=(_,_)=>
            {
                order.Remove(item.Id);
                if(check.IsChecked==true) order.Add(item.Id);
            };
            panel.Children.Add(check);
        }
        Form(t[split?"splitPages":"continuous"],panel,()=>
        {
            if(order.Count<2 || split && order.Count!=2)return false;
            Dispatcher.UIThread.Post(()=>Guard(()=>OpenPanes(order.ToArray(),false,split)));return true;
        });
    }

    private void OpenPanes(Guid[] ids,bool mini,bool split=false,Target? target=null)
    {
        if(!Flush())return;
        if(!ClosePanes())return;
        var window=panes=new Window {Title=t[mini?"mini":split?"splitPages":"continuous"],CanResize=true,
            Width=mini?445:split?1040:790,Height=mini?350:680,MinWidth=340,MinHeight=230,Background=Paper,
            RequestedThemeVariant=RequestedThemeVariant,WindowStartupLocation=mini?WindowStartupLocation.Manual:WindowStartupLocation.CenterOwner};
        if(mini) window.Position=new PixelPoint(Position.X+(int)((Bounds.Width-window.Width-22)*RenderScaling),
            Position.Y+(int)((Bounds.Height-window.Height-32)*RenderScaling));
        var alert=Label("",12,Accent);
        var recovery=new WrapPanel();
        recovery.IsVisible=false;
        var views=new Dictionary<Guid,(StackPanel Panel,Page Doc)>();
        var pendingPanes=new Dictionary<Guid,Page>();
        var paneAutosave=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(350)};
        var stack=new StackPanel {Spacing=22};
        var splitGrid=new Grid {ColumnDefinitions=new ColumnDefinitions("*,5,*")};
        var splitter=new GridSplitter {ResizeDirection=GridResizeDirection.Columns,Background=Rule};
        Grid.SetColumn(splitter,1);splitGrid.Children.Add(splitter);
        void Recover(Guid pid,Exception error)
        {
            alert.Text=FriendlyError(error.Message);
            ToolTip.SetTip(alert,error.Message);
            recovery.Children.Clear();
            recovery.IsVisible=true;
            recovery.Children.Add(ActionButton(L("Taslağı ayrı kaydet","Save draft separately"),()=>
            {
                if(!pendingPanes.TryGetValue(pid,out var draft))return;
                var copy=work!.Save(Page.New() with { Title=DisplayName(draft.Title)+L(" · Taslak"," · Draft"),
                    Blocks=DocumentCommands.Clone(draft.Blocks) });
                pendingPanes.Remove(pid);
                recovery.IsVisible=false;
                Render(work.Load(pid));
                RefreshList();
                alert.Text=t["saved"]+" · "+copy.Title;
            }));
            recovery.Children.Add(ActionButton(L("Karşılaştır","Compare"),()=>
            {
                if(!pendingPanes.TryGetValue(pid,out var draft))return;
                string Readable(Block block)=>EmbeddedViewSpec.Parse(block) is {} spec
                    ? (spec.ViewType=="chart"?L("Grafik","Chart"):"Kanban")+" · "+spec.Property+" · "+spec.Filter
                    : block.Text;
                var compare=Dialog09(L("Kayıt çakışması","Edit conflict"),760,460);
                Control SideBySide(string name,Page doc)=>GridOf("*","Auto,*",
                    (Label(name,15,Accent,true),0,0),
                    (new TextBox{Text=doc.Title+"\n\n"+string.Join("\n",doc.Blocks.Select(Readable)),
                        IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap},0,1));
                compare.Content=GridOf("*,*","*",(SideBySide(L("Kayıtlı","Saved"),work!.Load(pid)),0,0),
                    (SideBySide(L("Taslak","Draft"),draft),1,0));
                _=compare.ShowDialog(window);
            }));
            recovery.Children.Add(ActionButton(L("Dön","Resume"),()=>views[pid].Panel.GetVisualDescendants()
                .OfType<TextBox>().FirstOrDefault(x=>!x.IsReadOnly)?.Focus()));
        }
        void CommitPanes()
        {
            paneAutosave.Stop();
            if(pendingPanes.Count==0)return;
            foreach(var (pid,next) in pendingPanes.ToArray())
            {
                try
                {
                    if(!Flush())throw new InvalidOperationException(t["failed"]);
                    var before=work!.Load(pid);
                    var saved=work!.Save(next);
                    pendingPanes.Remove(pid);
                    if(pendingPanes.Count==0)recovery.IsVisible=false;
                    views[saved.Id]=(views[saved.Id].Panel,saved);
                    if(tabs.ContainsKey(saved.Id))tabs[saved.Id]=saved.Title;
                    if(before.Title!=saved.Title){RefreshList();UpdateTabs();}
                    alert.Text=t["saved"];
                }
                catch(Exception ex){Recover(pid,ex);break;}
            }
        }
        flushPanes=CommitPanes;
        paneAutosave.Tick+=(_,_)=>CommitPanes();
        void Edit(Page before,Page next,bool immediate=false)
        {
            if(before.ReadOnly || before==next)return;
            views[next.Id]=(views[next.Id].Panel,next);
            pendingPanes[next.Id]=next;
            alert.Text=t["pending"];
            if(immediate) CommitPanes();
            else { paneAutosave.Stop(); paneAutosave.Start(); }
        }
        void Render(Page doc,Guid? focus=null,int caret=0)
        {
            doc=MarkdownDocument.Expand(doc);
            var panel=views[doc.Id].Panel;
            views[doc.Id]=(panel,doc);
            panel.Children.Clear();
            Page Current()=>views[doc.Id].Doc;
            TextBox FieldFor(string text,double size)=>new() {Text=text,FontSize=size,Background=Brushes.Transparent,Foreground=Ink,
                IsReadOnly=doc.ReadOnly,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Padding=new Thickness(6)};
            var title=FieldFor(doc.Title,23);title.FontWeight=FontWeight.SemiBold;title.PlaceholderText=t["title"];
            title.TextChanging+=(_,_)=>Edit(Current(),Current() with {Title=title.Text??""});
            panel.Children.Add(title);
            panel.Children.Add(new Border {Height=1,Background=Rule});
            TextBox? lastBody=null;
            foreach(var (b,i) in doc.Blocks.Select((b,i)=>(b,i)))
            {
                if(b.Kind==BlockTypes.Sheet)
                {
                    var sheet=Sheet.Parse(b.Text);
                    var rows=new StackPanel();
                    var calc=new Calculation(id=>id==b.Id?sheet:work!.LoadSheet(id));
                    var cells=new TextBox[sheet.Height,sheet.Width];
                    void Refresh()
                    {
                        for(int row=0;row<sheet.Height;row++)
                        for(int col=0;col<sheet.Width;col++)
                            if(!cells[row,col].IsFocused) cells[row,col].Text=calc.Display(b.Id,row,col);
                    }
                    for(int r=0;r<sheet.Height;r++)
                    {
                        var row=Row();row.Spacing=1;
                        for(int c=0;c<sheet.Width;c++)
                        {
                            int y=r,x=c;
                            var cell=cells[y,x]=FieldFor("",14);
                            cell.AcceptsReturn=false;cell.Width=110;cell.MaxLength=2048;cell.Background=Side;
                            cell.IsReadOnly|=!Enabled(Modules.Sheets);
                            ToolTip.SetTip(cell,Sheet.Address(y,x));
                            bool setting=false;
                            cell.GotFocus+=(_,_)=>
                            {
                                setting=true;cell.Text=sheet[y,x];cell.SelectAll();setting=false;
                            };
                            cell.TextChanging+=(_,_)=>
                            {
                                if(cell.IsReadOnly || !cell.IsFocused || setting)return;
                                var value=(cell.Text??"").ReplaceLineEndings(" ").Replace('\t',' ');
                                if(sheet[y,x]==value)return;
                                sheet[y,x]=value;
                                var blocks=Current().Blocks.ToArray();
                                blocks[i]=b with {Text=sheet.ToString()};
                                Edit(Current(),Current() with {Blocks=blocks});
                                calc=new Calculation(id=>id==b.Id?sheet:work!.LoadSheet(id));
                                Refresh();
                            };
                            cell.LostFocus+=(_,_)=>Refresh();
                            row.Children.Add(cell);
                        }
                        rows.Children.Add(row);
                    }
                    Refresh();
                    panel.Children.Add(new ScrollViewer {Content=rows,MaxHeight=300,
                        HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto});
                    if(focus==b.Id)
                    {
                        var cell=CellAt(target?.Locator??"",sheet,out var r,out var c)?cells[r,c]:cells[0,0];
                        Dispatcher.UIThread.Post(()=>{cell.Focus();cell.BringIntoView();},DispatcherPriority.Loaded);
                    }
                    continue;
                }
                if(EmbeddedViewSpec.Parse(b) is {} spec)
                {
                    var name=spec.ViewType=="chart"?L("Grafik","Chart"):"Kanban";
                    panel.Children.Add(ActionButton(name+" · "+spec.Property+
                        (string.IsNullOrEmpty(spec.Filter)?"":" · "+spec.Filter)+"  ↗",()=>{
                        CommitPanes();
                        if(pendingPanes.Count==0)Board(spec.ViewType=="chart",spec);
                    }));
                    continue;
                }
                bool editable=DocumentCommands.Convertible(b);
                var box=FieldFor(b.Kind==BlockTypes.Query?t["results"]:b.Kind==BlockTypes.Reference?LiveText(b):b.Text,BodySize(b));
                box.AcceptsReturn=true;
                box.IsReadOnly|=!editable;
                if(b.Kind==BlockTypes.Heading)box.FontWeight=FontWeight.SemiBold;
                if(b.Kind==BlockTypes.Quote)box.FontStyle=FontStyle.Italic;
                if(b.Layout?.Fence!=null)box.FontFamily=new FontFamily("Consolas");
                if(DocumentCommands.Convertible(b))
                {
                    lastBody=box;
                    BindWritingHint(doc,title,box);
                    RichPresenter.Attach(box,b);
                }
                if(!box.IsReadOnly)
                {
                    box.TextChanging+=(_,_)=>
                    {
                        var current=Current();
                        var blocks=current.Blocks.ToArray();
                        blocks[i]=blocks[i].Edit(box.Text??"");
                        Edit(current,current with {Blocks=blocks});
                        ApplySpans(box,blocks[i]);
                    };
                    box.AddHandler(KeyDownEvent,(_,e)=>
                    {
                        if(e.KeyModifiers==PrimaryModifier && e.Key is Key.B or Key.I or Key.U)
                        {
                            e.Handled=true;
                            var flag=e.Key==Key.B?StyleFlags.Bold:e.Key==Key.I?StyleFlags.Italic:StyleFlags.Underline;
                            var current=Current();
                            var blocks=current.Blocks.ToArray();
                            var s=Math.Min(box.SelectionStart,box.SelectionEnd);
                            var en=Math.Max(box.SelectionStart,box.SelectionEnd);
                            if(blocks[i].Text.Length>0){
                                blocks[i]=blocks[i].Toggle(s,en,flag);
                                Edit(current,current with {Blocks=blocks});
                                ApplySpans(box,blocks[i]);
                            }
                            return;
                        }
                        if(e.Key!=Key.Enter || e.KeyModifiers!=KeyModifiers.None)return;
                        e.Handled=true;
                        var cur=Current();
                        var next=cur.Split(i,Math.Min(box.SelectionStart,box.SelectionEnd),Math.Max(box.SelectionStart,box.SelectionEnd));
                        Edit(cur,next,immediate:true);
                        if(Current().Revision!=cur.Revision)Render(Current(),next.Blocks[i+1].Id);
                    },Avalonia.Interactivity.RoutingStrategies.Tunnel);
                }
                if(b.Kind==BlockTypes.Task)
                {
                    var check=new CheckBox {IsChecked=b.Done,IsEnabled=!doc.ReadOnly};
                    check.IsCheckedChanged+=(_,_)=>
                    {
                        var blocks=Current().Blocks.ToArray();
                        blocks[i]=blocks[i] with {Done=check.IsChecked==true};
                        Edit(Current(),Current() with {Blocks=blocks});
                    };
                    panel.Children.Add(GridOf("Auto,*","Auto",(check,0,0),(box,1,0)));
                }
                else if(b.Kind==BlockTypes.Paragraph && b.Layout?.Marker is {Length:>0} marker)
                    panel.Children.Add(GridOf("Auto,*","Auto",(MarkerLabel(marker,box),0,0),(box,1,0)));
                else panel.Children.Add(box);
                if(focus==b.Id)Dispatcher.UIThread.Post(()=>{box.Focus();box.CaretIndex=caret;box.BringIntoView();},DispatcherPriority.Loaded);
            }
            if(!doc.ReadOnly)panel.Children.Add(new WritingSpace(()=>
            {
                var current=Current();
                if(HasBlankEnd(current) && lastBody!=null)
                {
                    lastBody.Focus();
                    lastBody.BringIntoView();
                    return;
                }
                var b=Block.New();
                Edit(current,current with {Blocks=[..current.Blocks,b]},immediate:true);
                if(Current().Revision!=current.Revision)Render(Current(),b.Id);
            }));
        }
        for(int i=0;i<ids.Length;i++)
        {
            var doc=work!.Load(ids[i]);
            var panel=new StackPanel {Margin=new Thickness(mini?12:24),Spacing=5,MaxWidth=doc.Info.Design?.Width??820};
            views[doc.Id]=(panel,doc);
            if(split)
            {
                var scroll=WritingScroll(panel,panel);
                Grid.SetColumn(scroll,i*2);splitGrid.Children.Add(scroll);
            }
            else stack.Children.Add(panel);
            Render(doc,target?.Block);
        }
        Control main=split?splitGrid:WritingScroll(stack,views[ids[^1]].Panel);
        alert.TextWrapping=TextWrapping.Wrap;
        window.Content=GridOf("*","*,Auto,Auto",(main,0,0),(recovery,0,1),(alert,0,2));
        window.Activated+=(_,_)=>Guard(()=>
        {
            CommitPanes();
            if(!Flush())return;
            foreach(var id in ids)
            {
                if(pendingPanes.ContainsKey(id))continue;
                var current=work!.Load(id);
                if(current.Revision!=views[id].Doc.Revision) Render(current);
            }
        });
        window.Closing+=(_,e)=>{CommitPanes(); if(pendingPanes.Count!=0)e.Cancel=true;};
        window.Closed+=(_,_)=>{paneAutosave.Stop();flushPanes=null;panes=null;Guard(RefreshFromPanes);};
        window.Show(this);
    }

    private void RefreshFromPanes()
    {
        flushPanes?.Invoke();
        if(work==null || !IsVisible || !Flush() || page==null)return;
        var current=work.Load(page.Id);
        if(current.Revision!=page.Revision || page.Blocks.Any(b=>b.Kind is BlockTypes.Reference or BlockTypes.Query))
        { page=current;ShowEditor(); }
    }
}
