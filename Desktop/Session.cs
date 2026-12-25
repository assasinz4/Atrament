using Avalonia.Input;
using Avalonia.Interactivity;
using System.Text.Json;

namespace Atrament;

internal sealed partial class Shell
{
    private sealed record Spot(Guid Block,int Cursor,double Scroll,string Cell);
    private sealed record Session(Guid? Active,Guid[] Tabs,Guid[] Folded,bool LeftHidden,bool Right,double Width,
        int Sort,Dictionary<Guid,Spot> Spots,bool Focus=false,bool GraphOpen=false,bool GraphActive=false,Guid? GraphCenter=null,Guid? GraphHome=null,Guid[]? Pins=null,int GraphPosition=int.MaxValue,Guid[]? Closed=null,Guid[]? Recent=null,string[]? Commands=null);
    private Dictionary<Guid,Spot> spots=[];
    private ScrollViewer? lastScroll;
    private Guid[] visibleIds=[];
    private int sortMode;
    private readonly List<Guid> trail=[];
    private int trailIndex=-1;
    private string SessionPath=>Path.Combine(Preferences.Folder,$"session-{work!.Id}-{(work.Space=="main"?"main":Guid.Parse(work.Space).ToString())}.json");

    private void CaptureSpot()
    {
        if(displayed is not Guid id || lastScroll==null || visibleIds.Length!=fields.Count || fields.Count==0) return;
        int i=Math.Clamp(activeBlock,0,fields.Count-1);
        var block=visibleIds[i];
        string address="";
        if(grids.TryGetValue(block,out var state))
            for(int r=0;r<state.Sheet.Height;r++)
            for(int c=0;c<state.Sheet.Width;c++)
                if(state.Cells[r,c].IsFocused) address=Sheet.Address(r,c);
        spots[id]=new(titleWasActive?Guid.Empty:block,titleWasActive?titleBox.CaretIndex:fields[i].CaretIndex,lastScroll.Offset.Y,address);
    }

    private void SaveSession()
    {
        if(work==null) return;
        CaptureSpot();
        Guard(()=>
        {
            var state=new Session(page?.Id,tabs.Keys.ToArray(),folded.ToArray(),collapsed,inspectorOpen,sidebarWidth,sortMode,spots,focusMode,mapTab!=null,MapActive,mapTab?.Center,mapTab?.Home,pinnedTabs.ToArray(),graphPosition,closedTabs.ToArray(),recentDocs.ToArray(),recentActions.ToArray());
            var tmp=SessionPath+Guid.NewGuid()+".tmp";
            File.WriteAllText(tmp,JsonSerializer.Serialize(state));
            File.Move(tmp,SessionPath,true);
        });
    }

    private void LoadSession()
    {
        lastTree=null;displayed=null;lastScroll=null;spots=[];sortMode=0;trail.Clear();trailIndex=-1;pendingTarget=null;
        pinnedTabs.Clear();closedTabs.Clear();recentDocs.Clear();recentActions.Clear();graphPosition=int.MaxValue;
        if(!File.Exists(SessionPath)) return;
        Guard(()=>
        {
            var session=JsonSerializer.Deserialize<Session>(File.ReadAllText(SessionPath))!;
            var docs=work!.List().ToDictionary(x=>x.Id);
            foreach(var id in session.Tabs) if(docs.TryGetValue(id,out var doc)) tabs[id]=doc.Title;
            if(session.Active is Guid active && docs.ContainsKey(active)) page=work.Load(active);
            if(session.GraphOpen)
            {
                mapTab=new GraphTab {
                    Home=session.GraphHome is Guid home && docs.ContainsKey(home)?home:null,
                    Center=session.GraphCenter is Guid center && docs.ContainsKey(center)?center:null
                };
                if(session.GraphActive)page=null;
            }
            pinnedTabs.UnionWith((session.Pins??[]).Where(id=>tabs.ContainsKey(id) || id==Guid.Empty && MapDocked));
            graphPosition=Math.Max(0,session.GraphPosition);
            closedTabs.AddRange(session.Closed??[]);recentDocs.AddRange(session.Recent??[]);recentActions.AddRange(session.Commands??[]);
            folded.UnionWith(session.Folded);
            collapsed=session.LeftHidden;inspectorOpen=session.Right;sidebarWidth=Math.Clamp(session.Width,216,360);
            spots=session.Spots??[];sortMode=session.Sort;focusMode=session.Focus && page!=null;
        });
    }

    private void Visit(Guid? id)
    {
        CaptureSpot();
        if(id==null || trailIndex>=0 && trail[trailIndex]==id) return;
        trail.RemoveRange(trailIndex+1,trail.Count-trailIndex-1);
        trail.Add(id.Value);
        if(trail.Count>100) trail.RemoveAt(0);
        trailIndex=trail.Count-1;
    }

    private void Navigate(int at)
    {
        if(at<0 || at>=trail.Count || !Flush()) return;
        trailIndex=at;
        OpenTab(trail[at]);
    }

    private static int HistoryShortcut(KeyEventArgs e)
    {
        if(OperatingSystem.IsMacOS())
        {
            if(e.KeyModifiers!=KeyModifiers.Meta)return 0;
            return e.Key switch {Key.OemOpenBrackets=>-1,Key.OemCloseBrackets=>1,_=>0};
        }
        if(e.KeyModifiers!=KeyModifiers.Alt)return 0;
        return e.Key switch {Key.Left=>-1,Key.Right=>1,_=>0};
    }

    private Button HistoryButton(int delta)
    {
        bool held=false;
        var button=ActionButton(delta<0?"←":"→",()=>{if(!held) Navigate(trailIndex+delta);held=false;});
        string keys=OperatingSystem.IsMacOS()?(delta<0?"⌘+[":"⌘+]"):(delta<0?"Alt+←":"Alt+→");
        ToolTip.SetTip(button,t[delta<0?"navBack":"navForward"]+" · "+keys);
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(450)};
        void Show()
        {
            timer.Stop();
            var menu=new ContextMenu();
            for(int i=trailIndex+delta;i>=0 && i<trail.Count;i+=delta)
            {
                var pos=i;
                menu.Items.Add(CommandItem(trail[i]==Guid.Empty?LinkMapName:DisplayName(work!.Load(trail[i]).Title),()=>Navigate(pos)));
            }
            if(menu.Items.Count>0) menu.Open(button);
        }
        timer.Tick+=(_,_)=>{held=true;Guard(Show);};
        button.AddHandler(PointerPressedEvent,(_,e)=>
        {
            held=false;
            if(e.GetCurrentPoint(button).Properties.IsRightButtonPressed){e.Handled=true;Guard(Show);}
            else timer.Start();
        },RoutingStrategies.Tunnel);
        button.AddHandler(PointerReleasedEvent,(_,_)=>timer.Stop(),RoutingStrategies.Tunnel);
        button.PointerCaptureLost+=(_,_)=>timer.Stop();
        return button;
    }

    private MenuItem CommandItem(string label,Action run)
    {
        var item=new MenuItem {Header=label};
        item.Click+=(_,_)=>Guard(run);
        return item;
    }

    private ContextMenu PageMenu(Guid id,bool tab)
    {
        var menu=new ContextMenu();
        menu.Items.Add(CommandItem(t["mini"],()=>OpenPanes([id],true)));
        if(view!=View.Trash)menu.Items.Add(CommandItem(L("Yerel bağlantı haritası","Local graph"),()=>LinkMap(id)));
        menu.Items.Add(CommandItem(t["splitPages"],()=>SelectPanes(true,id)));
        menu.Items.Add(CommandItem(t["continuous"],()=>SelectPanes(false,id)));
        if(tab) menu.Items.Add(CommandItem(t["closeOthers"],()=>
        {
            if(!Flush())return;
            if(MapDocked && !pinnedTabs.Contains(Guid.Empty)){RememberClosed(Guid.Empty);ResetMap();}
            foreach(var other in tabs.Keys.Where(k=>k!=id&&!pinnedTabs.Contains(k)).ToArray()){RememberClosed(other);tabs.Remove(other);}
            OpenTab(id);
        }));
        else
        {
            menu.Items.Add(CommandItem(t["child"],()=>NewPage(id)));
            menu.Items.Add(CommandItem(t["newFolder"],()=>NewFolder(id)));
            menu.Items.Add(CommandItem(t["move"],()=>{OpenTab(id);MovePage();}));
            menu.Items.Add(CommandItem(t["promote"],()=>
            {
                if(work!.Load(id).Parent is Guid parent)MoveTree(id,work.Load(parent).Parent);
            }));
            foreach(int step in new[]{-1,1})
            menu.Items.Add(CommandItem(t[step<0?"up":"down"],()=>
            {
                var ordered=Sorted(work!.List());
                var siblings=ordered.Where(x=>x.Parent==ordered.Single(y=>y.Id==id).Parent).ToList();
                int from=siblings.FindIndex(x=>x.Id==id),to=from+step;
                if(to<0 || to>=siblings.Count) return;
                MoveTree(id,siblings[from].Parent,siblings[to].Id,step>0);
            }));
        }
        return menu;
    }

    private List<PageInfo> Sorted(List<PageInfo> pages)=>sortMode switch
    {
        1=>pages,
        2=>pages.OrderBy(p=>p.Ordering==0?long.MaxValue:p.Ordering).ThenBy(p=>p.Title).ToList(),
        _=>pages.OrderBy(p=>DisplayName(p.Title),StringComparer.CurrentCultureIgnoreCase).ToList()
    };
}
