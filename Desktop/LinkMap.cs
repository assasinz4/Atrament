using Avalonia.Input;
using Avalonia.Media.TextFormatting;
using System.Globalization;

namespace Atrament;

internal sealed partial class Shell
{
    private string LinkMapName=>L("Bağlantı haritası","Link graph");
    private void BuildMap(GraphTab tab)
    {
        var workspace=work!;
        var catalog=workspace.NoteIndex(includeText:false,includeLinks:true);
        var center=tab.Center;
        var searchBox=tab.Search=Box();searchBox.Name="GraphSearch";
        searchBox.PlaceholderText=L("Ara · başlık, metin, tag:, path:","Search · title, text, tag:, path:");
        var index=new Lazy<WorldIndex>(()=>workspace.Index());
        var graph=new NoteSurface(this){Name="NoteGraph"};
        var statusLine=Label("",12,Muted);
        var legend=Label(L("━  Bağlantı      ┄  Belge yapısı","━  Link      ┄  Structure"),12,Muted);
        var focus=Label("",13,Accent,true);focus.MaxWidth=190;
        var depth=new Slider {Minimum=1,Maximum=6,Value=1,TickFrequency=1,IsSnapToTickEnabled=true,Width=86,Name="GraphDepth"};
        var depthName=Label("",12,Muted);
        var here=Row(focus,depthName,depth);
        var all=ActionButton(L("Tümü","All"),()=>{});
        var local=ActionButton(L("Yerel","Local"),()=>{});
        local.Name="GraphLocal";
        CheckBox Toggle(string name,string key,bool on)=>new(){Content=name,Name=key,IsChecked=on,MinHeight=27};
        var headings=Toggle(L("Başlıklar","Headings"),"GraphHeadings",true);
        var files=Toggle(L("Ekler","Attachments"),"GraphFiles",false);
        var references=Toggle(L("Sayfa referansları","Page references"),"GraphReferences",true);
        var tags=Toggle(L("Etiketler","Tags"),"GraphTags",false);
        var orphans=Toggle(L("Bağlantısız sayfalar","Orphans"),"GraphOrphans",true);
        var arrows=Toggle(L("Yön okları","Arrows"),"GraphArrows",true);
        var labels=Toggle(L("İsimleri göster","Show labels"),"GraphLabels",true);
        var options=new StackPanel {Spacing=6,Margin=new Thickness(16,8),Width=216,IsVisible=false};
        foreach(var control in new[]{headings,files,references,tags,orphans,arrows,labels})options.Children.Add(control);
        var sizes=new List<(Slider Slider,double Initial)>();
        void Adjust(string name,double initial,double min,double max,Action<double> set)
        {
            var slider=new Slider {Minimum=min,Maximum=max,Value=initial};
            sizes.Add((slider,initial));
            slider.ValueChanged+=(_,_)=>{set(slider.Value);graph.InvalidateVisual();};
            options.Children.Add(FieldRow(name,slider));
        }
        Adjust(L("Düğüm boyutu","Node size"),1,.4,2,x=>graph.NodeSize=x);
        Adjust(L("Çizgi kalınlığı","Link thickness"),1,.4,3,x=>graph.Thickness=x);
        Adjust(L("Bağlantı uzunluğu","Link distance"),130,65,270,x=>graph.Reposition(x));
        Adjust(L("Merkez çekimi","Center force"),.007,0,.035,x=>{graph.CenterForce=x;graph.Resume();});
        Adjust(L("İtme kuvveti","Repel force"),.12,.025,.32,x=>{graph.Repel=x;graph.Resume();});
        Adjust(L("Bağ çekimi","Link force"),.085,.015,.23,x=>{graph.Spring=x;graph.Resume();});
        var group=Box();group.PlaceholderText="tag:…";
        options.Children.Add(FieldRow(L("Renkle vurgula","Highlight group"),group));
        var color=Choices([L("Kehribar","Amber"),L("Mor","Purple"),L("Yeşil","Green")]);
        options.Children.Add(color);
        var settings=ActionButton(L("Görünüm","Display"),()=>{options.IsVisible=!options.IsVisible;graph.Focus();});
        var fit=ActionButton(L("Sığdır","Fit"),()=>{graph.Fit();graph.Focus();});
        var plus=ActionButton("＋",()=>graph.Zoom(1.25));
        var minus=ActionButton("−",()=>graph.Zoom(.8));
        void Visit(MapNode node,bool mini)
        {
            if(node.Kind=="tag")
            {
                searchBox.Text="tag:\""+node.Path.Replace("\"","")+"\"";
                return;
            }
            var target=new Target(node.Page,node.Kind=="page"?Guid.Empty:node.Id);
            if(mapTab!=tab || work!=workspace)return;
            Guard(()=>{
                if(mini)OpenPanes([node.Page],true,false,target);
                else {Jump(target);Activate();}
            });
        }
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(220)};
        graph.Open=node=>Visit(node,false);
        graph.More=node=>{
            if(node.Kind=="tag"){Visit(node,false);return;}
            var menu=new ContextMenu();
            menu.Items.Add(CommandItem(t["openLinked"],()=>Visit(node,false)));
            menu.Items.Add(CommandItem(t["mini"],()=>Visit(node,true)));
            menu.Items.Add(CommandItem(L("Buraya odaklan","Focus here"),()=>{center=node.Page;Refresh();}));
            menu.Open(graph);
        };
        void Refresh()
        {
            timer.Stop();
            if(mapTab!=tab || work!=workspace)return;
            tab.Center=center;
            var term=searchBox.Text?.Trim()??"";
            var filter=term.Length==0?null:workspace.List(View.Pages,term).Select(x=>x.Id).ToHashSet();
            var map=catalog.Map(headings.IsChecked==true,files.IsChecked==true);
            if(references.IsChecked==true)map=map.WithReferences(index.Value,asOf);
            map=map.Filter(center,(int)depth.Value,orphans.IsChecked==true,filter);
            if(tags.IsChecked==true)map=map.WithTags(index.Value);
            here.IsVisible=center.HasValue;
            focus.Text=DisplayName(map.Nodes.FirstOrDefault(n=>n.Id==center)?.Title??"");
            depthName.Text=L("Derinlik ","Depth ")+(int)depth.Value;
            all.Background=center==null?Tint:Brushes.Transparent;
            local.Background=center!=null?Tint:Brushes.Transparent;
            var highlight=group.Text?.Trim()??"";
            graph.Group=highlight.Length==0?[]:workspace.List(View.Pages,highlight).Select(n=>n.Id).ToHashSet();
            graph.GroupBrush=Brush.Parse(color.SelectedIndex switch {1=>"#A781E2",2=>"#30B493",_=>"#DB9C43"});
            graph.Show(map,center??tab.Home);
            if(tab.Window==null)ShowMapLinks(map,node=>Visit(node,false));
            var pages=map.Nodes.Count(n=>n.Kind=="page");
            var count=map.Edges.Count(e=>!e.Outline);
            statusLine.Text=pages==0?t["emptyList"]:L($"{pages} sayfa   ·   {count} bağlantı",$"{pages} pages   ·   {count} links");
            legend.IsVisible=headings.IsChecked==true || files.IsChecked==true || tags.IsChecked==true;
        }
        all.Click+=(_,_)=>Guard(()=>{center=null;Refresh();});
        local.Click+=(_,_)=>Guard(()=>{center=page?.Id??tab.Home;Refresh();});
        void Schedule(){timer.Stop();timer.Start();}
        timer.Tick+=(_,_)=>{timer.Stop();Guard(Refresh);};
        searchBox.TextChanging+=(_,_)=>Schedule();group.TextChanging+=(_,_)=>Schedule();
        color.SelectionChanged+=(_,_)=>Schedule();
        foreach(var option in new[]{headings,files,references,tags,orphans})option.IsCheckedChanged+=(_,_)=>Guard(Refresh);
        arrows.IsCheckedChanged+=(_,_)=>{graph.Arrows=arrows.IsChecked==true;graph.InvalidateVisual();};
        labels.IsCheckedChanged+=(_,_)=>{graph.Labels=labels.IsChecked==true;graph.InvalidateVisual();};
        depth.ValueChanged+=(_,_)=>Guard(Refresh);
        options.Children.Add(ActionButton(L("Sıfırla","Reset"),()=>{
            foreach(var (slider,initial) in sizes)slider.Value=initial;
            group.Text="";searchBox.Text="";color.SelectedIndex=0;
            headings.IsChecked=orphans.IsChecked=arrows.IsChecked=labels.IsChecked=true;
            files.IsChecked=tags.IsChecked=false;references.IsChecked=true;depth.Value=1;center=null;Refresh();
        }));
        var move=tab.Move=ActionButton(DetachName,()=>{if(tab.Window==null)DetachMap();else DockMap();},"detach",true);
        move.Name="MoveMap";
        var bar=GridOf("Auto,*,Auto","Auto",(Row(all,local),0,0),(searchBox,1,0),(Row(minus,plus,fit,settings,move),2,0));
        searchBox.Margin=new Thickness(12,0);
        var footer=GridOf("Auto,*,Auto","Auto",(statusLine,0,0),(here,1,0),(legend,2,0));
        here.HorizontalAlignment=HorizontalAlignment.Center;
        var frame=new Border {Child=graph,CornerRadius=new CornerRadius(9),ClipToBounds=true,Background=Side,Margin=new Thickness(0,10)};
        var body=GridOf("*,Auto","*",(frame,0,0),(new ScrollViewer {Content=options},1,0));
        var content=GridOf("*","Auto,*,Auto",(bar,0,0),(body,0,1),(footer,0,2));
        content.Margin=new Thickness(18,14);
        tab.Content=content;
        tab.Stop=()=>{timer.Stop();graph.Stop();};
        bool first=true;
        tab.Reload=()=>{
            if(!first)
            {
                catalog=workspace.NoteIndex(includeText:false,includeLinks:true);
                index=new Lazy<WorldIndex>(()=>workspace.Index());
            }
            center=tab.Center;
            local.IsEnabled=tab.Home.HasValue;
            Refresh();
            bool fitInitially=first;
            first=false;
            Dispatcher.UIThread.Post(()=>{
                if(mapTab!=tab || tab.Window==null && !MapActive)return;
                graph.Focus();
                if(fitInitially)graph.Fit();
            },DispatcherPriority.Loaded);
        };
    }

    private sealed class NoteSurface : Control
    {
        private sealed class Dot(MapNode node,Point position)
        {
            public readonly MapNode Node=node;
            public Point At=position;
            public Vector Force;
            public int Inbound;
            public readonly HashSet<Dot> Neighbors=[];
            public FormattedText? Label;
        }
        private readonly Shell shell;
        private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(20)};
        private Dot[] dots=[];
        private (Dot A,Dot B,bool Outline,bool Undirected)[] lines=[];
        private Dot? hover,drag;
        private Guid? active;
        private double scale=1,distance=130;
        private Vector pan;
        private Point last,down;
        private bool moving,pressed;
        private int remaining;
        public double NodeSize=1,Thickness=1,CenterForce=.007,Repel=.12,Spring=.085;
        public bool Arrows=true,Labels=true;
        public HashSet<Guid> Group=[];
        public IBrush GroupBrush=Brushes.Orange;
        public Action<MapNode>? Open,More;
        public NoteSurface(Shell shell)
        {
            this.shell=shell;Focusable=true;ClipToBounds=true;
            timer.Tick+=(_,_)=>Step();
            DetachedFromVisualTree+=(_,_)=>Stop();
        }
        public void Stop()=>timer.Stop();
        private NoteMap? previous;
        public void Show(NoteMap map,Guid? current)
        {
            if(previous!=null && previous.Nodes.SequenceEqual(map.Nodes) && previous.Edges.SequenceEqual(map.Edges))
            {
                active=current;hover=null;InvalidateVisual();return;
            }
            previous=map;
            Stop();hover=drag=null;active=current;pressed=moving=false;
            ToolTip.SetTip(this,null);
            dots=map.Nodes.OrderByDescending(n=>n.Id==current).Select((n,i)=>{
                double angle=i*2.399963,rad=Math.Sqrt(i)*73;
                return new Dot(n,new Point(Math.Cos(angle)*rad,Math.Sin(angle)*rad));
            }).ToArray();
            var lookup=dots.ToDictionary(d=>d.Node.Id);
            lines=map.Edges.Select(x=>(lookup[x.From],lookup[x.To],x.Outline,x.Undirected)).ToArray();
            foreach(var (a,b,outline,undirected) in lines)
            {
                a.Neighbors.Add(b);b.Neighbors.Add(a);
                if(!outline)b.Inbound++;
                if(undirected)a.Inbound++;
            }
            Fit();Reposition(distance);
        }
        public void Resume()=>Reposition(distance);
        public void Reposition(double length)
        {
            distance=length;
            remaining=dots.Length>2000?30:92;
            if(dots.Length>1)timer.Start();
        }
        // Local repulsion uses a spatial grid. Link springs only follow stored edges.
        private void Step()
        {
            if(--remaining<=0){Stop();return;}
            var cells=new Dictionary<(int,int),List<Dot>>();
            double width=distance*1.35;
            foreach(var d in dots)d.Force=new Vector(-d.At.X,-d.At.Y)*CenterForce;
            foreach(var d in dots)
            {
                int x=(int)Math.Floor(d.At.X/width),y=(int)Math.Floor(d.At.Y/width);
                for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)
                    if(cells.TryGetValue((i,j),out var others))foreach(var b in others)
                    {
                        Vector v=d.At-b.At;double r=v.Length;
                        if(r>width)continue;
                        var push=(r<.01?new Vector(1,0):v/r)*((width-r)*Repel);
                        d.Force+=push;b.Force-=push;
                    }
                if(!cells.TryGetValue((x,y),out var bucket))cells[(x,y)]=bucket=[];
                bucket.Add(d);
            }
            foreach(var (a,b,outline,undirected) in lines)
            {
                Vector v=a.At-b.At;double r=Math.Max(1,v.Length);
                var spring=v/r*((r-distance*(outline?.75:1))*Spring);
                a.Force-=spring;b.Force+=spring;
            }
            foreach(var d in dots)
                if(d!=drag)d.At+=d.Force*(Math.Min(1,18/Math.Max(1,d.Force.Length))*Math.Min(1,remaining/32d));
            InvalidateVisual();
        }
        private Point Center=>new(Bounds.Width/2,Bounds.Height/2);
        private Point Screen(Dot d)=>Center+pan+new Vector(d.At.X,d.At.Y)*scale;
        public void Fit()
        {
            pan=default;scale=1;
            if(dots.Length>0 && Bounds.Width>0)
            {
                var x=dots.Max(d=>Math.Abs(d.At.X));var y=dots.Max(d=>Math.Abs(d.At.Y));
                scale=Math.Clamp(Math.Min(Bounds.Width/(2*x+220),Bounds.Height/(2*y+135)),.015,1.2);
            }
            InvalidateVisual();
        }
        public void Zoom(double factor,Point? at=null)
        {
            double next=Math.Clamp(scale*factor,.01,5);
            var offset=(at??Center)-Center;
            pan=offset-(offset-pan)*(next/scale);scale=next;InvalidateVisual();
        }
        private double Radius(Dot d)=>NodeSize*Math.Clamp(Math.Sqrt(scale),.38,2)*
            ((d.Node.Kind=="page"?8:5)+Math.Min(14,Math.Sqrt(d.Inbound)*2.8));
        private Dot? Hit(Point p)=>dots.LastOrDefault(d=>
        {
            var pt=Screen(d);var radius=Radius(d);
            if(((Vector)(pt-p)).Length<=radius+5)return true;
            if(d.Label==null || !Labels || scale<.49 && d.Node.Id!=active)return false;
            return new Rect(pt.X-d.Label.Width/2,pt.Y+radius+7,d.Label.Width,d.Label.Height).Contains(p);
        });
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            Zoom(Math.Pow(1.18,e.Delta.Y),e.GetPosition(this));e.Handled=true;
        }
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var p=e.GetPosition(this);Focus();
            if(e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            {
                if(Hit(p) is {} node)More?.Invoke(node.Node);e.Handled=true;return;
            }
            if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
            drag=Hit(p);last=down=p;pressed=true;moving=false;e.Pointer.Capture(this);e.Handled=true;
        }
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var p=e.GetPosition(this);
            if(pressed)
            {
                if(((Vector)(p-down)).Length>4)moving=true;
                if(!moving)return;
                Stop();
                if(drag==null)pan+=p-last;else drag.At+=(p-last)/scale;
                last=p;InvalidateVisual();return;
            }
            var hit=Hit(p);
            if(hover==hit)return;
            hover=hit;
            Cursor=new Cursor(hit==null?StandardCursorType.Arrow:StandardCursorType.Hand);
            ToolTip.SetTip(this,hit?.Node.Path);
            InvalidateVisual();
        }
        protected override void OnPointerExited(PointerEventArgs e){hover=null;InvalidateVisual();}
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e){pressed=false;drag=null;}
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if(!pressed)return;
            var target=drag;pressed=false;drag=null;e.Pointer.Capture(null);e.Handled=true;
            if(!moving && target!=null)Open?.Invoke(target.Node);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            var amount=e.KeyModifiers.HasFlag(KeyModifiers.Shift)?90:32;
            switch(e.Key)
            {
                case Key.Left: pan+=new Vector(amount,0);break;
                case Key.Right: pan-=new Vector(amount,0);break;
                case Key.Up: pan+=new Vector(0,amount);break;
                case Key.Down: pan-=new Vector(0,amount);break;
                case Key.Add:case Key.OemPlus:Zoom(1.2);break;
                case Key.Subtract:case Key.OemMinus:Zoom(1/1.2);break;
                case Key.Home:Fit();break;
                default:return;
            }
            e.Handled=true;InvalidateVisual();
        }

        public override void Render(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(Bounds.Size));
            var muted=shell.Muted;var ink=shell.Ink;var accent=shell.Accent;
            var line=new Pen(muted,Thickness);
            var branch=new Pen(muted,Thickness,DashStyle.Dash);
            var hot=new Pen(accent,Thickness*1.6);
            var heading=Brush.Parse(shell.dark?"#6BC9B2":"#228475");
            var file=Brush.Parse(shell.dark?"#D8ADF4":"#9361A6");
            foreach(var (a,b,outline,undirected) in lines)
            {
                bool near=hover!=null && (a==hover || b==hover);
                using var opacity=dc.PushOpacity(near?1:hover!=null?.10:outline?.32:.57);
                var pen=outline?branch:near?hot:line;
                var x=Screen(a);var y=Screen(b);
                if(a==b){dc.DrawEllipse(null,pen,x-new Vector(0,Radius(a)),Radius(a),Radius(a));continue;}
                dc.DrawLine(pen,x,y);
                if(!Arrows || outline || undirected || scale<.28 || ((Vector)(y-x)).Length<1)continue;
                var v=(y-x)/((Vector)(y-x)).Length;
                var tip=y-v*(Radius(b)+2);var normal=new Vector(-v.Y,v.X)*3.5;
                dc.DrawLine(pen,tip,tip-v*7+normal);
                dc.DrawLine(pen,tip,tip-v*7-normal);
            }
            foreach(var d in dots)
            {
                var pt=Screen(d);
                if(pt.X < -170 || pt.X>Bounds.Width+170 || pt.Y< -60 || pt.Y>Bounds.Height+60)continue;
                bool near=hover==d || hover?.Neighbors.Contains(d)==true;
                bool focused=d.Node.Id==active;
                var brush=Group.Contains(d.Node.Page)?GroupBrush:d.Node.Kind==BlockTypes.Heading?heading:
                    d.Node.Kind=="tag"?GroupBrush:d.Node.Kind==BlockTypes.File?file:focused||near?accent:muted;
                var radius=Radius(d);
                using var opacity=dc.PushOpacity(hover==null || near?1:.19);
                dc.DrawEllipse(brush,null,pt,radius,radius);
                if(focused || hover==d)dc.DrawEllipse(null,hot,pt,radius+4,radius+4);
                if(!near && (!Labels || scale<.49 && !focused))continue;
                d.Label??=new FormattedText(shell.DisplayName(d.Node.Title).ReplaceLineEndings(" "),CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,new Typeface(FontFamily.Default),13,ink){MaxTextWidth=142,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
                dc.DrawText(d.Label,new Point(pt.X-d.Label.Width/2,pt.Y+radius+7));
            }
        }
    }
}

