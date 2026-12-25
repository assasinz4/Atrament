using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Atrament;

internal sealed partial class Shell
{
    private readonly OrderedDictionary<Guid,string> tabs=[];
    private readonly HashSet<Guid> pinnedTabs=[];
    private readonly List<Guid> closedTabs=[];
    private readonly List<string> recentActions=[];
    private readonly List<Guid> recentDocs=[];
    private int graphPosition=int.MaxValue;
    private IEnumerable<Guid> OrderedTabs()
    {
        var order=tabs.Keys.ToList();
        if(MapDocked)order.Insert(Math.Min(graphPosition,order.Count),Guid.Empty);
        return order.OrderByDescending(pinnedTabs.Contains);
    }
    private void RememberClosed(Guid id)
    {
        closedTabs.Remove(id);closedTabs.Insert(0,id);
        if(closedTabs.Count>30)closedTabs.RemoveAt(30);
    }
    private void ReopenTab()
    {
        if(work==null || !Flush())return;
        var pages=work.List().Select(p=>p.Id).ToHashSet();
        while(closedTabs.Count>0)
        {
            var id=closedTabs[0];closedTabs.RemoveAt(0);
            if(id==Guid.Empty){if(mapTab==null){LinkMap();return;}continue;}
            if(!pages.Contains(id) || tabs.ContainsKey(id))continue;
            OpenTab(id);return;
        }
        status.Text=L("Kapalı sekme yok","No closed tabs");
    }
    private void MoveTab(Guid id,Guid target,bool after)
    {
        if(id==target || pinnedTabs.Contains(id)!=pinnedTabs.Contains(target))return;
        var order=TabIds.ToList();
        if(!order.Contains(target) || !order.Remove(id))return;
        order.Insert(order.IndexOf(target)+(after?1:0),id);
        if(MapDocked)graphPosition=order.IndexOf(Guid.Empty);
        var docs=order.Where(x=>x!=Guid.Empty).Select(x=>(Id:x,Title:tabs[x])).ToArray();
        tabs.Clear();
        foreach(var doc in docs)tabs.Add(doc.Id,doc.Title);
        UpdateTabs();
    }
    private void TabActions(Button open,Guid id)
    {
        var menu=open.ContextMenu!;
        menu.Items.Insert(0,CommandItem(pinnedTabs.Contains(id)?L("Sabitlemeyi kaldır","Unpin tab"):L("Sekmeyi sabitle","Pin tab"),()=>{
            if(!pinnedTabs.Add(id))pinnedTabs.Remove(id);
            UpdateTabs();
        }));
        menu.Items.Insert(1,CommandItem(L("Kapatılan sekmeyi aç","Reopen closed tab")+" · "+KeyFor("reopen"),ReopenTab));
        double? start=null;
        bool dragged=false,after=false;
        Border? marker=null;
        void Reset()
        {
            if(marker!=null){marker.Opacity=1;marker=null;}
        }
        open.AddHandler(PointerPressedEvent,(_,e)=>{
            if(e.GetCurrentPoint(open).Properties.IsLeftButtonPressed)start=e.GetPosition(tabBar).X;
        },RoutingStrategies.Tunnel);
        open.AddHandler(PointerMovedEvent,(_,e)=>{
            if(start is not double x || !e.GetCurrentPoint(open).Properties.IsLeftButtonPressed)return;
            if(!dragged && Math.Abs(e.GetPosition(tabBar).X-x)<6)return;
            e.Handled=dragged=true;e.Pointer.Capture(open);
            Reset();
            foreach(var tab in tabBar.Children.OfType<Border>())
            {
                var p=e.GetPosition(tab);
                if(p.X<0 || p.X>tab.Bounds.Width || p.Y<0 || p.Y>tab.Bounds.Height ||
                    tab.Tag is not Guid candidate || candidate==id || pinnedTabs.Contains(candidate)!=pinnedTabs.Contains(id))continue;
                marker=tab;after=p.X>=tab.Bounds.Width/2;tab.Opacity=.55;break;
            }
        },RoutingStrategies.Tunnel);
        open.AddHandler(PointerReleasedEvent,(_,e)=>{
            start=null;
            if(!dragged)return;
            e.Handled=true;dragged=false;
            var other=marker?.Tag;Reset();e.Pointer.Capture(null);
            if(other is Guid drop)MoveTab(id,drop,after);
        },RoutingStrategies.Tunnel);
        open.PointerCaptureLost+=(_,_)=>{start=null;dragged=false;Reset();};
    }
    private readonly HashSet<Guid> folded=[];
    private StackPanel tabBar=new();

    private string DisplayName(string title)=>string.IsNullOrWhiteSpace(title) ? t["title"] : title;

    private Control TabStrip()
    {
        tabBar=Row();
        tabBar.ContextMenu=new ContextMenu{Items={CommandItem(L("Kapatılan sekmeyi aç","Reopen closed tab")+" · "+KeyFor("reopen"),ReopenTab)}};
        tabBar.Spacing=3;
        var scroller=new ScrollViewer { Content=tabBar, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled };
        var add=ActionButton(t["new"],()=>NewPage(),"plus",true);
        var nav=Design.Kind==InterfaceKind.Mac?new StackPanel():Row(HistoryButton(-1),HistoryButton(1));
        var classic=Design.Kind==InterfaceKind.Classic;
        if(Design.Kind is InterfaceKind.Mac or InterfaceKind.Gnome)add.IsVisible=false;
        return new Border { Name="DocumentTabs",Background=Design.Kind==InterfaceKind.Windows?Paper:Side,
            Padding=new Thickness(8,2), MinHeight=Design.TabHeight,
            BorderThickness=classic?default:new Thickness(0,0,0,1),BorderBrush=Rule,
            Child=GridOf("Auto,*,Auto","*",(nav,0,0),(scroller,1,0),(add,2,0)) };
    }

    private void UpdateTabs()
    {
        if (page is { Trashed:false }) tabs[page.Id]=page.Title;
        if(page is {Trashed:false} current){recentDocs.Remove(current.Id);recentDocs.Insert(0,current.Id);if(recentDocs.Count>12)recentDocs.RemoveAt(12);}
        tabBar.Children.Clear();
        mapButton.Background=MapActive?Tint:Brushes.Transparent;
        currentViewButton.Background=MapActive?Brushes.Transparent:Tint;
        foreach (var id in TabIds)
        {
            var title=id==Guid.Empty?LinkMapName:tabs[id];
            var selected=id==CurrentTab;
            var open=ActionButton(DisplayName(title),()=>OpenTab(id));
            open.Content=Label((pinnedTabs.Contains(id)?"◆  ":"")+DisplayName(title),13,selected ? Accent : Muted,selected);
            open.MaxWidth=172;
            open.ContextMenu=id==Guid.Empty?GraphMenu():PageMenu(id,true);
            TabActions(open,id);
            if(id==Guid.Empty)open.Name="LinkMapTab";
            ToolTip.SetTip(open,DisplayName(title));
            var close=ActionButton(t["closeTab"],()=>CloseTab(id),"close",true);
            close.Padding=new Thickness(4);
            var row=Row(open,close);
            row.Spacing=0;
            var style=Design.Kind;
            var line=selected && style is InterfaceKind.Windows or InterfaceKind.Plasma;
            var tab=new Border { Tag=id,Child=row, CornerRadius=new CornerRadius(style==InterfaceKind.Classic?5:Design.Radius),
                BorderThickness=line?new Thickness(0,0,0,2):default,BorderBrush=Accent,
                Background=selected && !line?Tint:Brushes.Transparent };
            tabBar.Children.Add(tab);
            if (selected) Dispatcher.UIThread.Post(()=>tab.BringIntoView(),DispatcherPriority.Loaded);
        }
    }

    private void OpenTab(Guid id)
    {
        if (id==Guid.Empty){ActivateMap();return;}
        if (!Flush()) return;
        page=work!.Load(id);
        if (view!=View.Pages) { view=View.Pages; Draw(); }
        else { RefreshList(); ShowEditor(); }
    }

    private void CloseTab(Guid id)
    {
        if(id==Guid.Empty){CloseMap();return;}
        if (!tabs.ContainsKey(id) || !Flush()) return;
        var index=TabIds.Where(x=>x!=Guid.Empty).ToList().IndexOf(id);
        RememberClosed(id);pinnedTabs.Remove(id);
        tabs.Remove(id);
        histories.Remove(id);
        if (id!=page?.Id) { UpdateTabs(); return; }
        if (tabs.Count>0) OpenTab(TabIds.Where(x=>x!=Guid.Empty).ElementAt(Math.Min(index,tabs.Count-1)));
        else if(MapDocked)ActivateMap();
        else { page=null; RefreshList(); ShowEditor(); }
    }

    private async void MovePage()
    {
        if (page==null || !Flush()) return;
        try
        {
            var all=work!.List();
            var excluded=Hierarchy.Descendants(all.Concat(work.List(View.Trash)),page.Id);
            var options=Hierarchy.Tree(all, new HashSet<Guid>()).Where(x=>!excluded.Contains(x.Item.Id)).ToList();
            var destinations=new ListBox();
            destinations.Items.Add(t["root"]);
            foreach (var (item,depth) in options)
                destinations.Items.Add(new string(' ',Math.Min(20,depth)*3)+DisplayName(item.Title));
            destinations.SelectedIndex=options.FindIndex(x=>x.Item.Id==page.Parent)+1;
            var dialog=new Window { Width=430,Height=440,MinWidth=300,MinHeight=260,Title=t["move"],
                WindowStartupLocation=WindowStartupLocation.CenterOwner, RequestedThemeVariant=RequestedThemeVariant };
            var save=ActionButton(t["move"],()=>dialog.Close(destinations.SelectedIndex),primary:true);
            var buttons=Row(ActionButton(t["cancel"],()=>dialog.Close(-1)),save);
            buttons.HorizontalAlignment=HorizontalAlignment.Right;
            var grid=GridOf("*","40,*,54",(Label(DisplayName(page.Title),17,Ink,true),0,0),(destinations,0,1),(buttons,0,2));
            grid.Margin=new Thickness(18);
            dialog.Content=grid;
            var selected=await dialog.ShowDialog<int?>(this);
            if (selected is null or <0) return;
            var previous=page;
            Guid? target=selected==0 ? null : options[selected.Value-1].Item.Id;
            if (target==page.Parent) return;
            MoveTree(previous.Id,target);
        }
        catch (Exception ex) { Error(ex.Message); }
    }
}
