using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Atrament;

internal sealed partial class Shell
{
    private (Control? WindowBar,Control DocumentArea) ComposeWorkspace(Button toggle,Button workspace,
        Control identity,Button atlas,Button details,Control tabs,Control body)
    {
        var utilities=Row(studioHost,atlas,details);
        var kind=Design.Kind;
        Border Header(Control content,bool solid=false) => new Border
        {
            Background=solid?Side:Paper, BorderBrush=Rule, BorderThickness=new Thickness(0,0,0,1),
            Padding=new Thickness(kind==InterfaceKind.Classic?14:10,0), MinHeight=Design.HeaderHeight, Child=content
        };
        Control Document(Control? top=null,Control? bottom=null)
        {
            if(bottom!=null)return GridOf("*","Auto,*,Auto",(tabs,0,0),(body,0,1),(bottom,0,2));
            return top==null?GridOf("*","Auto,*",(tabs,0,0),(body,0,1)):
                GridOf("*","Auto,Auto,*",(top,0,0),(tabs,0,1),(body,0,2));
        }
        Button NewDocument(bool iconOnly=false)=>ActionButton(t["new"],()=>NewPage(),"plus",iconOnly,primary:true);
        Button Search()=>ActionButton(t["search"],FocusWorkspaceSearch,"findIcon",true);

        switch(kind)
        {
            case InterfaceKind.Windows:
            {
                var windowsHeader=Header(GridOf("Auto,*,Auto","*",(Row(toggle,workspace),0,0),
                    (identity,1,0),(Row(Search(),status,utilities),2,0)),true);
                return (windowsHeader,Document());
            }
            case InterfaceKind.Mac:
            {
                workspace.HorizontalAlignment=HorizontalAlignment.Center;
                var segmented=Row(HistoryButton(-1),HistoryButton(1));
                segmented.Spacing=1;segmented.Background=Tint;
                var macHeader=Header(GridOf("*,Auto,*","*",(Row(toggle,segmented),0,0),(workspace,1,0),
                    (Right(Row(Search(),NewDocument(true),utilities)),2,0)),true);
                return (macHeader,Document());
            }
            case InterfaceKind.Gnome:
            {
                workspace.HorizontalAlignment=HorizontalAlignment.Center;
                var gnomeHeader=Header(GridOf("*,Auto,*","*",(Row(toggle,NewDocument(true)),0,0),
                    (workspace,1,0),(Right(Row(Search(),utilities)),2,0)),true);
                return (gnomeHeader,Document());
            }
            case InterfaceKind.Plasma:
            {
                var menu=DesktopMenu();
                var command=Header(GridOf("Auto,*,Auto","*",
                    (Row(toggle,ActionButton(t["open"],()=>Pick("open"),"workspace"),NewDocument(),Search()),0,0),
                    (identity,1,0),(Row(status,utilities),2,0)));
                return (GridOf("*","Auto,Auto",(menu,0,0),(command,0,1)),Document());
            }
            case InterfaceKind.Cinnamon:
            {
                var menu=DesktopMenu();
                var toolbar=Header(GridOf("Auto,*,Auto","*",(Row(toggle,NewDocument(),Search()),0,0),
                    (identity,1,0),(Row(status,utilities),2,0)),true);
                toolbar.BorderThickness=new Thickness(0,1,0,0);
                return (menu,Document(bottom:toolbar));
            }
            default:
            {
                utilities.Children.Insert(2,status);
                var header=Header(GridOf("Auto,*,Auto","*",(Row(toggle,workspace),0,0),(identity,1,0),
                    (utilities,2,0)));
                return (null,Document(header));
            }
        }
    }

    private static T Right<T>(T control) where T:Control
    {
        control.HorizontalAlignment=HorizontalAlignment.Right;
        return control;
    }

    private Control PlaceWindowBar(Control? bar,Control content)
    {
        var root=bar==null?GridOf("*","*",(content,0,0)):GridOf("*","Auto,*",(bar,0,0),(content,0,1));
        root.Name=Design.Kind+"Workspace";
        return root;
    }

    private Control DesktopMenu()
    {
        var menu=new Avalonia.Controls.Menu { Name="WorkspaceMenuBar",Background=Side,Padding=new Thickness(7,0) };
        foreach(var (title,commands) in MenuGroups())
        {
            var section=new MenuItem { Header=title };
            foreach(var (caption,run) in commands)section.Items.Add(CommandItem(caption,run));
            menu.Items.Add(section);
        }
        // Keep the active workspace name visible beside the conventional menus.
        var label=Label(work!.Name,13,Muted,true);
        label.HorizontalAlignment=HorizontalAlignment.Right;
        label.Margin=new Thickness(0,0,14,0);
        return GridOf("*,Auto","Auto",(menu,0,0),(label,1,0));
    }

    private IEnumerable<(string Title,IEnumerable<(string,Action)> Commands)> MenuGroups()
    {
        IEnumerable<(string,Action)> files=work==null
            ? [(t["open"],()=>Pick("open")),(t["create"],()=>WorkspaceDestination())]
            : WorkspaceCommands();
        yield return (L("_Dosya","_File"),files);
        if(work!=null)
        {
            yield return (L("_Görünüm","_View"),new (string,Action)[]
            {
                (L("Kenar çubuğu","Sidebar"),ToggleSidebar),
                (t["inspector"],ToggleInspector),(LinkMapName,()=>LinkMap()),(t["focus"],ToggleFocus),
                (L("Sayfada bul","Find on page"),()=>FindOpen())
            });
        }
        yield return (L("_Ayarlar","_Settings"),new (string,Action)[]
        {
            (InterfaceGalleryName,()=>OpenInterfaceGallery()),
            (L("Klavye kısayolları","Keyboard shortcuts"),ShortcutDialog),
            (t["updates"],UpdateDialog)
        });
    }

    private void ConfigureNativeMenu()
    {
        if(!OperatingSystem.IsMacOS())return;
        var menu=new NativeMenu();
        foreach(var (title,commands) in MenuGroups())
        {
            var submenu=new NativeMenu();
            foreach(var (label,run) in commands)
            {
                var item=new NativeMenuItem(label);
                item.Click+=(_,_)=>Guard(run);
                submenu.Items.Add(item);
            }
            menu.Items.Add(new NativeMenuItem(title.Replace("_","")) {Menu=submenu});
        }
        NativeMenu.SetMenu(this,menu);
    }

    private bool compactWorkspace,inspectorOverlay;
    private void ToggleSidebar()
    {
        if(!Flush())return;
        var snapshot=CaptureEditorView();
        collapsed=!collapsed;
        inspectorOverlay=false;
        Draw();RestoreEditorView(snapshot);Remember();
    }

    private void ToggleInspector()
    {
        if(!Flush())return;
        if(compactWorkspace)
        {
            inspectorOverlay=!inspectorOverlay;
            DrawInspector();arrangeSidebar?.Invoke();
            return;
        }
        var snapshot=CaptureEditorView();
        inspectorOpen=!inspectorOpen;
        Draw();RestoreEditorView(snapshot);Remember();
    }

    private void FocusWorkspaceSearch()
    {
        if(work==null)return;
        if(focusMode)ToggleFocus();
        if(collapsed)ToggleSidebar();
        search.Focus();search.SelectAll();
    }

    private Thickness SidebarPadding()=>Design.Kind switch
    {
        InterfaceKind.Windows=>new(6,9,8,8),
        InterfaceKind.Mac=>new(12,11,10,8),
        InterfaceKind.Gnome=>new(10,12,10,8),
        InterfaceKind.Plasma=>new(7,6,7,6),
        InterfaceKind.Cinnamon=>new(9,7,9,6),
        _=>new(14,16,14,10)
    };

    private Control? BuildSidebarTop(StackPanel top,StackPanel destinations,Control brand,
        Button create,Control treeHeader,Button sort)
    {
        switch(Design.Kind)
        {
            case InterfaceKind.Windows:
                top.Margin=new Thickness(8,0,0,0);
                top.Children.Add(create);
                top.Children.Add(search);
                top.Children.Add(treeHeader);
                destinations.Width=34;destinations.Margin=new Thickness(0,0,0,4);
                return new Border {Child=destinations,BorderBrush=Rule,BorderThickness=new Thickness(0,0,1,0),
                    Padding=new Thickness(0,3,4,0), VerticalAlignment=VerticalAlignment.Stretch};
            case InterfaceKind.Mac:
                top.Children.Add(search);
                top.Children.Add(new Border {Background=Rule,Height=1,Margin=new Thickness(4,1)});
                top.Children.Add(destinations);
                top.Children.Add(treeHeader);
                return null;
            case InterfaceKind.Gnome:
            {
                var selector=ActionButton(t[view.ToString().ToLowerInvariant()],()=>{},"expanded");
                Menu(selector,Enum.GetValues<View>().Where(VisibleView)
                    .Select(v=>(t[v.ToString().ToLowerInvariant()],(Action)(()=>SelectView(v)))).ToArray());
                mapButton.HorizontalContentAlignment=HorizontalAlignment.Left;
                ((Grid)treeHeader).Children.Remove(sort);
                top.Children.Add(GridOf("*,Auto","Auto",(selector,0,0),(sort,1,0)));
                top.Children.Add(search);
                destinations.Children.Remove(mapButton);
                top.Children.Add(mapButton);
                return null;
            }
            case InterfaceKind.Plasma:
                top.Children.Add(treeHeader);
                top.Children.Add(search);
                top.Children.Add(destinations);
                return null;
            case InterfaceKind.Cinnamon:
                top.Children.Add(search);
                top.Children.Add(treeHeader);
                top.Children.Add(destinations);
                return null;
            default:
                top.Children.Add(brand);
                top.Children.Add(create);
                top.Children.Add(search);
                top.Children.Add(destinations);
                top.Children.Add(treeHeader);
                return null;
        }
    }

    private Control DocumentCommandsBar(StackPanel tools,StackPanel actions,double width)
    {
        var slots=tools.Children.ToArray();
        var more=actions.Children.FirstOrDefault() as Button;
        var overflow=more?.Flyout as MenuFlyout;
        int extras=0;
        tools.ClipToBounds=true;
        void Fit(double available)
        {
            if(available<=0 || slots.Length==0)return;
            if(overflow==null)return;
            if(overflow.IsOpen)overflow.Hide();
            while(extras>0){overflow.Items.RemoveAt(0);extras--;}
            var remain=available;
            foreach(var control in slots)
            {
                control.IsVisible=remain>=control.Width;
                remain-=control.Width;
                if(control.IsVisible || control is not Button original)continue;
                var entry=CommandItem(Avalonia.Automation.AutomationProperties.GetName(original)??"",()=>
                {
                    if(original.IsEnabled)original.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                });
                if(original.Flyout is MenuFlyout submenu)
                    foreach(var item in submenu.Items.OfType<MenuItem>())
                        entry.Items.Add(CommandItem(item.Header?.ToString()??"",()=>item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent))));
                overflow.Items.Insert(extras++,entry);
            }
            if(extras>0)overflow.Items.Insert(extras++,new Separator());
        }
        foreach(var c in slots)
        {
            if(c is Button btn)
            {
                if(double.IsNaN(btn.Width))btn.Width=32;
                btn.Padding=new Thickness(3,1);btn.HorizontalContentAlignment=HorizontalAlignment.Center;
            }
            else {c.Width=1;c.Margin=new Thickness(0);}
        }
        tools.SizeChanged+=(_,e)=>Fit(e.NewSize.Width);
        var bar=new Border {Name="DocumentToolbar",BorderBrush=Rule,
            Child=GridOf("*,Auto","Auto",(tools,0,0),(actions,1,0))};
        switch(Design.Kind)
        {
            case InterfaceKind.Windows:
                bar.Background=Side;
                bar.Padding=new Thickness(12,5);
                bar.BorderThickness=new Thickness(0,0,0,1);
                break;
            case InterfaceKind.Mac:
                bar.MaxWidth=width;
                bar.Margin=new Thickness(26,8,26,0);
                bar.Background=Side;
                bar.CornerRadius=new CornerRadius(8);
                bar.Padding=new Thickness(6,2);
                break;
            case InterfaceKind.Gnome:
                bar.Margin=new Thickness(12,6,12,0);
                bar.Padding=new Thickness(4,2);
                bar.BorderThickness=new Thickness(0,0,0,1);
                break;
            case InterfaceKind.Plasma:
                bar.Padding=new Thickness(8,1);
                bar.BorderThickness=new Thickness(0,0,0,1);
                break;
            case InterfaceKind.Cinnamon:
                bar.Background=Side;
                bar.Padding=new Thickness(8,3);
                bar.BorderThickness=new Thickness(0,0,0,1);
                break;
            default:
                bar.MaxWidth=width;
                bar.Margin=new Thickness(36,30,36,0);
                bar.Padding=new Thickness(0,0,0,9);
                bar.BorderThickness=new Thickness(0,0,0,1);
                break;
        }
        return bar;
    }
}

