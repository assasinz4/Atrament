using Avalonia.Controls.Primitives;

namespace Atrament;

internal sealed partial class Shell
{
    private Control Diagram(WorldIndex index,Action<Guid> go,string filter,bool tree=false)
    {
        var matches=index.Edges(asOf).Where(edge=>(edge.Record.Name+" "+edge.Record.Binding?.Usage+
            " "+index.Entries[edge.Origin].Title+" "+index.Entries[edge.Destination].Title)
            .Contains(filter,StringComparison.CurrentCultureIgnoreCase)).ToList();
        var types=matches.Select(x=>x.Record.Name).Distinct().Order().ToList();
        var choice=Choices(types.Prepend(t["allLinks"]));
        if(tree)
        {
            var flip=new CheckBox { Content=t["reverseTree"] };
            var rows=new StackPanel {Spacing=2};
            void Render()
            {
                rows.Children.Clear();
                var visible=matches.Where(e=>choice.SelectedIndex<=0 || e.Record.Name==types[choice.SelectedIndex-1]);
                foreach(var item in index.Tree(visible,flip.IsChecked==true))
                {
                    var node=index.Entries[item.Id];
                    var title=(item.Repeated?"↩  ":item.Depth>0?"└  ":"")+DisplayName(node.Title);
                    var button=ActionButton(title,()=>go(node.Id));
                    button.Content=Row(Label(title,14,item.Repeated?Muted:Ink,true),Label(item.Label,12,Accent));
                    button.Margin=new Thickness(Math.Min(item.Depth,25)*22,0,0,0);
                    rows.Children.Add(button);
                }
                if(rows.Children.Count==0) rows.Children.Add(Label(t["emptyList"]));
            }
            choice.SelectionChanged+=(_,_)=>Render();flip.IsCheckedChanged+=(_,_)=>Render();
            Render();
            return new StackPanel {Spacing=10,Children={Pair(choice,flip),rows}};
        }
        var zoom=new Slider {Minimum=.5,Maximum=1.6,Value=1};
        var canvas=new Canvas {Background=Side};
        void LayoutGraph()
        {
            canvas.Children.Clear();
            var edges=matches.Where(x=>choice.SelectedIndex<=0 || x.Record.Name==types[choice.SelectedIndex-1])
                .Select(x=>(Source:x.Origin,Target:x.Destination,x.Record.Name,Neutral:x.Record.Binding?.Direction==Direction.Undirected)).ToList();
            var nodes=edges.SelectMany(e=>new[]{e.Source,e.Target}).Distinct().ToList();
            var parents=edges.ToLookup(x=>x.Target);
            var children=edges.ToLookup(x=>x.Source);
            var degree=nodes.ToDictionary(n=>n,n=>parents[n].Count());
            var levels=nodes.ToDictionary(n=>n,_=>0);
            var roots=new Queue<Guid>(nodes.Where(n=>degree[n]==0));
            while(roots.TryDequeue(out var src))
                foreach (var child in children[src])
                {
                    levels[child.Target]=Math.Max(levels[child.Target],levels[src]+1);
                    if (--degree[child.Target]==0) roots.Enqueue(child.Target);
                }
            var layers=nodes.GroupBy(n=>levels[n]).OrderBy(x=>x.Key).ToList();
            var width=Math.Max(820,layers.Select(g=>g.Count()).DefaultIfEmpty().Max()*210);
            var positions=new Dictionary<Guid,Point>();
            var z=zoom.Value;
            canvas.Width=width*z;canvas.Height=Math.Max(260,layers.Count*155)*z;
            foreach(var layer in layers)
            {
                var i=0;
                foreach(var node in layer)
                    positions[node]=new Point((++i)*width*z/(layer.Count()+1),(layer.Key*155+60)*z);
            }
            foreach(var edge in edges)
            {
                var a=positions[edge.Source];var b=positions[edge.Target];
                var same=a.Y==b.Y;
                var mid=new Point((a.X+b.X)/2,(a.Y+b.Y)/2+(same?60*z:0));
                Stroke(canvas,a,mid,Muted);
                Stroke(canvas,mid,b,Muted);
                var label=Label((edge.Neutral ? "— " : same ? a.X<b.X ? "→ " : "← " : "↓ ")+edge.Name,12*z,Accent);
                label.Background=Paper; label.MaxWidth=134*z;
                Put(canvas,label,mid.X-42*z,mid.Y-9*z);
            }
            foreach(var (id,p) in positions)
            {
                var e=index.Entries[id];
                var button=ActionButton(e.Title,()=>go(id));
                button.Width=156*z;button.Height=50*z;button.Background=Tint;
                button.Content=Label(DisplayName(e.Title),14*z,Ink,true);
                ToolTip.SetTip(button,e.Info.Kind+" · "+work!.Preview(id));
                Put(canvas,button,p.X-78*z,p.Y-25*z);
            }
            if (nodes.Count==0) Put(canvas,Label(t["emptyList"]),25,25);
        }
        choice.SelectionChanged+=(_,_)=>LayoutGraph();
        zoom.ValueChanged+=(_,_)=>LayoutGraph();
        LayoutGraph();
        return new StackPanel {Spacing=10,Children={Pair(choice,zoom),
            new ScrollViewer { Height=420,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Content=canvas } }};
    }
}
