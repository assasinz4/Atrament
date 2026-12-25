using Avalonia.Input;
using Avalonia.Controls.Primitives;

namespace Atrament;

internal sealed partial class Shell
{
    // A tool tab is never a workspace page. Guid.Empty is only used by the tab strip and navigation trail.
    private sealed class GraphTab
    {
        public Guid? Home,Center;
        public Control? Content;
        public Window? Window;
        public Action? Reload,Stop;
        public Button? Move;
        public TextBox? Search;
    }
    private GraphTab? mapTab;
    private Button mapButton=new();
    private bool MapDocked=>mapTab is {Window:null};
    private bool MapActive=>MapDocked && page==null;
    private Guid? CurrentTab=>MapActive?Guid.Empty:page?.Id;
    private IEnumerable<Guid> TabIds=>OrderedTabs();
    private string DetachName=>L("Ayrı pencereye taşı","Move to separate window");
    private string DockName=>L("Sekmelere geri taşı","Move back to tabs");

    private void LinkMap(Guid? center=null)
    {
        if(work==null || !Flush())return;
        mapTab??=new();
        mapTab.Center=center;
        ActivateMap();
    }

    private void ActivateMap()
    {
        if(work==null || !Flush())return;
        mapTab??=new();
        if(page is {Trashed:false,Folder:false})mapTab.Home=page.Id;
        if(mapTab.Window is {} window)
        {
            mapTab.Reload?.Invoke();
            window.Activate();
            return;
        }
        page=null;
        // Rebuild the workspace chrome when entering from focus mode.
        if(focusMode || view!=View.Pages)
        {
            focusMode=false;view=View.Pages;Draw();
        }
        else {RefreshList();ShowEditor();}
    }

    private ContextMenu GraphMenu()
    {
        var menu=new ContextMenu();
        menu.Items.Add(CommandItem(DetachName,DetachMap));
        menu.Items.Add(CommandItem(t["closeOthers"],()=>{
            if(!Flush())return;
            foreach(var id in tabs.Keys.Where(x=>!pinnedTabs.Contains(x)).ToArray()){RememberClosed(id);tabs.Remove(id);}
            page=null;RefreshList();ShowEditor();
        }));
        menu.Items.Add(CommandItem(t["closeTab"],CloseMap));
        return menu;
    }

    private void RestorePage(Guid? home)
    {
        if(home is Guid id && tabs.ContainsKey(id))OpenTab(id);
        else if(tabs.Count>0)OpenTab(tabs.Keys.Last());
        else {page=null;RefreshList();ShowEditor();}
    }

    private void ResetMap()
    {
        var old=mapTab;
        mapTab=null;
        old?.Stop?.Invoke();
        old?.Window?.Close();
    }

    private void CloseMap()
    {
        if(mapTab==null)return;
        RememberClosed(Guid.Empty);pinnedTabs.Remove(Guid.Empty);
        bool active=MapActive;
        var home=mapTab.Home;
        ResetMap();
        if(active)RestorePage(home);
        else UpdateTabs();
    }

    private void ShowMapTab()
    {
        var tab=mapTab!;
        if(tab.Content==null)BuildMap(tab);
        var host=new Border();
        editor.Content=host;
        MountMap(tab,host);
    }

    private void MountMap(GraphTab tab,Border host)
    {
        if(tab.Content!.Parent is Border old)old.Child=null;
        host.Child=tab.Content;
        var move=tab.Move!;
        var label=tab.Window==null?DetachName:DockName;
        if(move.Content is Avalonia.Controls.Shapes.Path icon)
            icon.RenderTransform=new RotateTransform(tab.Window==null?0:180);
        ToolTip.SetTip(move,label);
        Avalonia.Automation.AutomationProperties.SetName(move,label);
        tab.Reload!();
    }

    private void DetachMap()
    {
        if(!MapDocked || !Flush())return;
        var tab=mapTab!;
        bool active=MapActive;
        if(tab.Content==null)BuildMap(tab);
        var win=Dialog09(LinkMapName,1040,730);
        win.MinWidth=660;
        var host=new Border();
        tab.Window=win;
        if(active)RestorePage(tab.Home);
        else UpdateTabs();
        win.Content=host;
        win.Closed+=(_,_)=>{
            if(mapTab!=tab || tab.Window!=win)return;
            tab.Stop?.Invoke();
            mapTab=null;
        };
        win.KeyDown+=(_,e)=>{
            if(e.Key==Key.Escape || e.Key==Key.W && e.KeyModifiers==PrimaryModifier)win.Close();
        };
        MountMap(tab,host);
        win.Show(this);
    }

    private void DockMap()
    {
        if(mapTab?.Window is not {} win || !Flush())return;
        mapTab.Window=null;
        win.Close();
        ActivateMap();
    }

    private void ShowMapLinks(NoteMap map,Action<MapNode> open)
    {
        if(!MapActive)return;
        var nodes=map.Nodes.ToDictionary(x=>x.Id);
        var rows=map.Edges.Where(e=>!e.Outline).Select(e=>(Source:nodes[e.From],Target:nodes[e.To],e.Undirected))
            .OrderBy(x=>x.Source.Path).ThenBy(x=>x.Target.Path).ToList();
        referenceArea.IsVisible=rows.Count>0;
        if(rows.Count==0){referenceArea.Content=null;return;}
        var list=new ListBox {Name="MapLinks",Background=Brushes.Transparent,BorderThickness=new Thickness(0),
            MaxHeight=Math.Max(48,referenceArea.MaxHeight-30),FontSize=13,
            ItemsSource=rows.Select(r=>DisplayName(r.Source.Path)+(r.Undirected?" — ":" → ")+DisplayName(r.Target.Path)).ToArray()};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        list.SelectionChanged+=(_,_)=>{
            if(MapActive && list.SelectedIndex>=0)open(rows[list.SelectedIndex].Target);
        };
        var caption=Label(L("BAĞLANTILAR","LINKS")+"  ·  "+rows.Count,11,Muted,true);
        caption.Margin=new Thickness(6,6,0,4);
        referenceArea.Content=new StackPanel {Children={caption,list}};
    }
}

