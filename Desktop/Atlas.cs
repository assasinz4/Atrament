using Avalonia.Controls.Primitives;

namespace Atrament;

internal sealed partial class Shell
{
    private string lastMode="state";

    private async void AtlasMenuAction()
    {
        if (!Flush() || work==null) return;
        try
        {
            var dialog=new Window {Title=t["Atlas"]+" · "+work.Name,Width=1120,Height=750,MinWidth=820,MinHeight=540,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,RequestedThemeVariant=RequestedThemeVariant,Background=Paper};
            var modes=new[]{"state","timeline","graph","writing","matrix","library","inbox","tree","review","duplicates","impact","branches","gallery","orphans","arcs","query"};
            var index=work.Index();
            var main=index;
            var scenarios=work.Scenarios();
            string ModeLabel(string m)=>m=="matrix"?L("Görünüm matrisi","Appearance matrix"):t[m];
            var mode=Choices(modes.Select(ModeLabel),Math.Max(0,Array.IndexOf(modes,lastMode)));
            var scenario=Choices(scenarios.Select(x=>x.Name).Prepend(t["main"]));
            Guid? Branch()=>scenario.SelectedIndex<=0 ? null : scenarios[scenario.SelectedIndex-1].Id;
            var year=Box(asOf);
            var viewpoints=main.Entries.Values.SelectMany(x=>x.Info.Facts).Select(f=>f.Perspective)
                .Where(x=>x.Length>0).Distinct().Order().ToList();
            var perspective=Choices(viewpoints.Prepend(t["allPerspectives"]));
            year.PlaceholderText=t["asof"];
            var searchBox=Box();
            searchBox.PlaceholderText=t["filter"];
            var list=new StackPanel { Spacing=6,Margin=new Thickness(0,6,10,12) };
            var scroll=new ScrollViewer {Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            var previewHost=new StackPanel {Spacing=8,Margin=new Thickness(14)};
            var previewPane=new Border {Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),
                Width=300,IsVisible=false,Child=new ScrollViewer {Content=previewHost}};
            var report=Label("",13,Accent);
            var selected=new HashSet<Guid>();
            var media=new List<Avalonia.Media.Imaging.Bitmap>();
            void ReleaseImages() { foreach (var image in media) image.Dispose(); media.Clear(); }
            dialog.Closed+=(_,_)=>ReleaseImages();

            void Leave(Action next)
            {
                dialog.Close();
                Dispatcher.UIThread.Post(()=>Guard(next));
            }
            void Go(Guid id)=>Leave(()=>OpenTab(id));
            void ShowPreview(Entry entry)
            {
                previewHost.Children.Clear();
                previewPane.IsVisible=true;
                previewHost.Children.Add(Label(DisplayName(entry.Title),17,Ink,true));
                var meta=string.Join(" · ",new[]{entry.Info.Kind,t["role"+entry.Meta.Role],entry.Info.Canon,index.Resolve(entry.Id)?.Caption}.Where(x=>!string.IsNullOrEmpty(x)).Distinct());
                if(meta.Length>0)previewHost.Children.Add(Label(meta,12,Accent,true));
                var excerpt=work.Preview(entry.Id);
                if(excerpt.Length>0){var ex=Label(excerpt,13,Muted);ex.TextWrapping=TextWrapping.Wrap;previewHost.Children.Add(ex);}
                foreach(var f in entry.Info.Facts.Where(f=>index.Active(f,asOf)).Take(12))
                    previewHost.Children.Add(Label($"{f.Name}: {index.DisplayValue(entry,f,asOf,t["unknown"])}",13,Ink));
                previewHost.Children.Add(Row(
                    ActionButton(L("Sayfayı aç","Open page"),()=>Go(entry.Id),primary:true),
                    ActionButton(t["edit"],()=>Leave(()=>{OpenTab(entry.Id);EditWorld(Branch());})),
                    ActionButton(t["close"],()=>{previewPane.IsVisible=false;},"close",true)));
            }
            void Item(Entry entry,string subtitle,Action? action=null,string? icon=null)
            {
                var button=ActionButton(DisplayName(entry.Title),()=>Go(entry.Id));
                var desc=Label(subtitle,13,Muted);
                desc.TextWrapping=TextWrapping.Wrap;
                button.Content=new StackPanel { Spacing=4,Children={Label(DisplayName(entry.Title),15,Ink,true),desc} };
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                ToolTip.SetTip(button,work.Preview(entry.Id));
                var peek=ActionButton(L("Önizle","Inspect"),()=>ShowPreview(entry),"inspector",true);
                Control extra=action==null ? peek : Row(peek,ActionButton(t[icon!],action));
                list.Children.Add(new Border {Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=new Thickness(8,6),
                    Child=GridOf("*,Auto","Auto",(button,0,0),(extra,1,0))});
            }

            void Populate()
            {
                list.Children.Clear(); ReleaseImages(); selected.Clear();
                scroll.Offset=default;
                var query=searchBox.Text?.Trim()??"";
                var all=index.Entries.Values.Where(e=>TableQuery.Match(e,query)).OrderBy(e=>e.Title).ToList();
                var ids=all.Select(x=>x.Id).ToHashSet();
                var branch=Branch();
                var current=page is { ReadOnly:false } ? page : null;
                lastMode=modes[mode.SelectedIndex];
                report.Text=ModeLabel(lastMode)+"   ·   "+(asOf?.ToString()??t["allYears"]);
                string Caption(Entry e)=>string.Join("  ·  ",new[]{e.Info.Kind,t["role"+e.Meta.Role],e.Info.Canon,index.Resolve(e.Id)?.Caption}.Where(x=>!string.IsNullOrEmpty(x)).Distinct());
                switch (lastMode)
                {
                    case "state":
                        foreach (var e in all)
                        {
                            var lines=new List<string>{Caption(e)};
                            if (e.Meta.Role==Role.Character && asOf is long y) lines.Add(t["age"]+"  "+(index.Age(e.Id,y)??t["unknown"]));
                            foreach (var g in e.Info.Facts.GroupBy(x=>x.Name))
                            {
                                var rendered=g.Where(f=>index.Active(f,asOf)).Select(f=>
                                    index.DisplayValue(e,f,asOf,t["unknown"])+
                                    (f.Perspective=="" ? "" : "  ·  "+f.Perspective)+(f.Source=="" ? "" : "  ·  "+f.Source));
                                lines.Add(g.Key+"   "+string.Join(" / ",rendered.DefaultIfEmpty(t["unknown"])));
                            }
                            Item(e,string.Join("\n",lines),()=>Leave(()=>{OpenTab(e.Id);EditWorld(branch);}),"edit");
                        }
                        break;
                    case "timeline":
                        foreach (var (e,date) in all.SelectMany(x=>index.Occurrences(x.Id,asOf).Select(d=>(x,d)))
                            .OrderBy(pair=>pair.d.Year).ThenBy(pair=>pair.d.Day))
                        {
                            Item(e,date.Caption+"    ·    "+e.Info.Kind+"   "+(e.Meta.Date?.Anchor is Guid a ?
                                " ↳ "+index.Entries.GetValueOrDefault(a)?.Title : ""));
                        }
                        if (asOf==null) foreach(var e in all.Where(e=>e.Meta.Date!=null && index.Resolve(e.Id)==null)) Item(e,t["unknown"]);
                        break;
                    case "query":
                        list.Children.Add(QueryView(index,all,Go,asOf,query,perspective.SelectedIndex<=0?null:perspective.SelectedItem as string,branch,q=>Leave(()=>Embed(q))));
                        break;
                    case "arcs":
                        list.Children.Add(ArcView(index,all,Go,asOf));
                        break;
                    case "orphans":
                        var links=work.References();
                        var incoming=links.Values.SelectMany(x=>x).ToHashSet();
                        foreach(var e in all.Where(e=>!incoming.Contains(e.Id) && links[e.Id].Count==0)) Item(e,Caption(e));
                        break;
                    case "graph":
                        list.Children.Add(Diagram(index,Go,query));
                        break;
                    case "writing":
                        int total=0;
                        var wordCounts=work.WordCounts();
                        foreach(var e in all.Where(x=>x.Meta.Role is Role.Book or Role.Chapter or Role.Scene or Role.Plot or Role.Mystery)
                            .OrderBy(x=>x.Meta.Order))
                        {
                            var count=wordCounts.GetValueOrDefault(e.Id);
                            total+=count;
                            var people=e.Info.Facts.Where(f=>f.Target!=null).Select(f=>(f.Binding?.Usage is {Length:>0} use ? use : f.Name)+
                                " · "+index.Entries.GetValueOrDefault(f.Target!.Value)?.Title);
                            Item(e,$"{e.Meta.Order}   {Caption(e)}   ·   {count}/{(e.Meta.Goal==0 ? "—" : e.Meta.Goal)} {t["words"]}   "+
                                (e.Meta.Complete ? "✓" : "○")+"\n"+string.Join("   ",people));
                        }
                        report.Text+="    ·    "+total+" "+t["words"];
                        break;
                    case "matrix":
                        list.Children.Add(MatrixView(index,Go));
                        break;
                    case "library":
                        foreach(var e in all.Where(e=>e.Meta.Role is Role.Research or Role.Word or Role.Table))
                            Item(e,Caption(e)+"\n"+work.Preview(e.Id)+"\n"+string.Join(" · ",e.Info.Facts.Select(f=>f.Name+" "+f.Value)));
                        break;
                    case "inbox":
                        foreach(var e in all.Where(x=>x.Meta.Role==Role.Inbox)) Item(e,work.Preview(e.Id));
                        break;
                    case "tree":
                        list.Children.Add(Diagram(index,Go,query,true));
                        break;
                    case "review":
                        foreach(var issue in index.Check().Where(x=>ids.Contains(x.Page)))
                            Item(index.Entries[issue.Page],(issue.Excepted ? t["excepted"]+" · " : "")+
                                t[issue.Code]+"  ["+issue.Code+"]  ·  "+issue.Detail);
                        foreach (var e in all.Where(x=>!x.Meta.Complete && (x.Title.Length==0 || x.Meta.Role is Role.Inbox or Role.Chapter or Role.Scene ||
                            (x.Info.Facts.Length==0 && work.Preview(x.Id)=="")))) Item(e,t["incomplete"]);
                        break;
                    case "duplicates":
                        foreach(var group in index.Duplicates())
                            foreach(var e in group.Where(x=>ids.Contains(x.Id)))
                                if (current!=null && current.Id!=e.Id && group.Any(x=>x.Id==current.Id))
                                    Item(e,group.Key+" · "+Caption(e),()=>Leave(()=>MergeDialog(e.Id)),"merge");
                                else Item(e,group.Key+" · "+Caption(e));
                        break;
                    case "impact":
                        if (current==null) break;
                        foreach (var (id,depth) in index.Affected(current.Id).OrderBy(x=>x.Value))
                            if (ids.Contains(id)) Item(index.Entries[id],depth+"  ·  "+Caption(index.Entries[id]));
                        break;
                    case "branches":
                        list.Children.Add(ActionButton(t["branchNew"],()=>Leave(BranchDialog),"plus"));
                        if (branch is not Guid branchId) break;
                        foreach (var change in work.Changes(branchId))
                        {
                            if (!main.Entries.TryGetValue(change.Page,out var before)) continue;
                            var after=index.Entries[change.Page];
                            var conflict=!before.Info.Same(change.Baseline);
                            var select=new CheckBox {Content=DisplayName(before.Title),IsEnabled=!conflict};
                            select.IsCheckedChanged+=(_,_)=>{ if (select.IsChecked==true) selected.Add(before.Id);else selected.Remove(before.Id); };
                            list.Children.Add(select);
                            var diff=Label((conflict ? t["conflict"]+"  ·  " : "")+
                                (main.Resolve(before.Id)?.Caption??"—")+"  →  "+(index.Resolve(after.Id)?.Caption??"—")+"   "+before.Info.Canon+" → "+after.Info.Canon,13,Muted);
                            list.Children.Add(diff);
                            var full=Label(CompareEntries(before,after),13,Muted);
                            full.TextWrapping=TextWrapping.Wrap;
                            list.Children.Add(new Expander {Header=t["compare"],Content=full});
                        }
                        list.Children.Add(ActionButton(t["mergeSelected"],()=>
                        {
                            if(selected.Count==0) return;
                            Leave(()=>{ work.MergeScenario(branchId,selected); ReloadWorld(); });
                        }));
                        break;
                    case "gallery":
                        var allById=all.ToDictionary(x=>x.Id);
                        foreach (var (pid,block) in work.ImageBlocks())
                            if (allById.TryGetValue(pid,out var e))
                                AddThumbnail(list,e,block,media,Go);
                        break;
                }
                if (list.Children.Count==0) list.Children.Add(Label(t["emptyList"],15,Muted));
            }
            void Refresh()
            {
                try
                {
                    previewPane.IsVisible=false;previewHost.Children.Clear();
                    asOf=Year(year);
                    var raw=Branch() is Guid b ? work.Index(b) : main;
                    index=raw.Project(asOf,perspective.SelectedIndex<=0 ? null : (string?)perspective.SelectedItem);
                    Populate();
                }
                catch(Exception ex) {report.Text=ex.Message;}
            }
            mode.SelectionChanged+=(_,_)=>Refresh();
            scenario.SelectionChanged+=(_,_)=>Refresh();
            perspective.SelectionChanged+=(_,_)=>Refresh();
            var apply=ActionButton(t["apply"],Refresh,primary:true);
            apply.IsDefault=true;
            mode.MinWidth=155;scenario.MinWidth=125;perspective.MinWidth=165;year.MinWidth=135;
            var advanced=Row(perspective,year);
            var expand=new ToggleButton{Content=L("Filtreler","Filters"),IsVisible=false};
            var filters=GridOf("Auto,Auto,*,Auto,Auto,Auto","Auto,Auto",(mode,0,0),(scenario,1,0),(searchBox,2,0),(expand,3,0),(advanced,4,0),(apply,5,0));
            void FitFilters()
            {
                bool narrow=filters.Bounds.Width<1000;
                expand.IsVisible=narrow;
                Grid.SetColumn(advanced,narrow?0:4);
                Grid.SetRow(advanced,narrow?1:0);
                Grid.SetColumnSpan(advanced,narrow?6:1);
                advanced.IsVisible=!narrow || expand.IsChecked==true;
                expand.Content=L("Filtreler","Filters")+((year.Text?.Length>0 || perspective.SelectedIndex>0)?" •":"");
            }
            filters.SizeChanged+=(_,_)=>FitFilters();
            expand.IsCheckedChanged+=(_,_)=>FitFilters();
            filters.RowSpacing=4;
            filters.ColumnSpacing=8;
            var more=ActionButton(t["tools"],()=>{},"more",true);
            Menu(more,(t["template"],()=>Leave(FromTemplate)),(t["random"],()=>Leave(RandomPage)),(t["generate"],()=>Leave(Generator)),
                (t["wiki"],()=>Leave(PublishDialog)),(t["branchNew"],()=>Leave(BranchDialog)));
            var tools=Row(ActionButton(t["capture"],()=>Leave(Capture),"plus"),more);
            if(page is { ReadOnly:false })
            {
                tools.Children.Insert(0,ActionButton(t["worldEdit"],()=>Leave(()=>EditWorld(Branch())),"entities"));
                tools.Children.Insert(1,ActionButton(t["map"],()=>Leave(()=>MapDialog(Branch())),"workspace"));
            }
            var bar=GridOf("*,Auto","Auto",(Label(t["Atlas"],21,Ink,true),0,0),(tools,1,0));
            var contentGrid=GridOf("*,Auto","*",(scroll,0,0),(previewPane,1,0));
            contentGrid.ColumnSpacing=12;
            var layout=GridOf("*","52,Auto,32,*",(bar,0,0),(filters,0,1),(report,0,2),(contentGrid,0,3));
            dialog.Content=new Border {Padding=new Thickness(24,12,24,18),Background=Paper,Child=layout};
            Refresh();
            await dialog.ShowDialog(this);
            DrawInspector();
        }
        catch(Exception ex) {Error(ex.Message);}
    }
}
