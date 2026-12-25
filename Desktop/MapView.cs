using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Input;
using Avalonia.Media;
using Line=Avalonia.Controls.Shapes.Line;

namespace Atrament;

internal sealed partial class Shell
{
    private static bool IsImage(Block b)=>b.Kind==BlockTypes.File &&
        new[]{".jpg",".jpeg",".png",".webp",".bmp"}.Contains(Path.GetExtension(b.Text),StringComparer.OrdinalIgnoreCase);

    private Bitmap Decode(Block b,int width)
    {
        using var bytes=new MemoryStream(work!.ReadAsset(b));
        return Bitmap.DecodeToWidth(bytes,width);
    }

    private void AddThumbnail(StackPanel panel,Entry e,Block b,List<Bitmap> images,Action<Guid> open)
    {
        try
        {
            var bitmap=Decode(b,360);
            images.Add(bitmap);
            var button=ActionButton(b.Text,()=>open(e.Id));
            button.Content=new StackPanel { Spacing=6,Children={
                new Image {Source=bitmap,MaxHeight=200,Width=360,Stretch=Stretch.Uniform},Label(e.Title+"  ·  "+b.Text,13,Accent)} };
            panel.Children.Add(button);
        }
        catch(Exception ex) {panel.Children.Add(Label(ex.Message));}
    }

    private static void Put(Canvas canvas,Control control,double x,double y)
    {
        Canvas.SetLeft(control,x);
        Canvas.SetTop(control,y);
        canvas.Children.Add(control);
    }

    private static void Stroke(Canvas canvas,Point a,Point b,IBrush color,double width=2)
    {
        canvas.Children.Add(new Line {StartPoint=a,EndPoint=b,Stroke=color,StrokeThickness=width,IsHitTestVisible=false});
    }

    private async void MapDialog(Guid? scenario=null)
    {
        if (page is not {ReadOnly:false} || !Flush()) return;
        var images=page.Blocks.Where(IsImage).ToList();
        if (images.Count==0) { Error(t["attachMap"]);return; }
        Bitmap? bitmap=null;
        try
        {
            var index=work!.Index(scenario);
            var map=Choices(images.Select(x=>x.Text));
            var window=new Window {Width=1080,Height=740,MinWidth=800,MinHeight=530,Title=t["map"]+" · "+page.Title,
                RequestedThemeVariant=RequestedThemeVariant,Background=Paper,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var canvas=new Canvas {Background=Side,ClipToBounds=true};
            var viewport=new ScrollViewer {Content=canvas,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Side};
            var zoom=new Slider {Minimum=0.4,Maximum=4,Value=1};
            var layer=Box(t["baseLayer"]);
            var title=Box();
            var shape=Choices(t["shapes"].Split('|'));
            var target=PageChoice(index.Entries.Values.Where(x=>x.Id!=page.Id),null);
            var since=Box(); var until=Box();
            var year=Box(asOf);
            year.Name="MapYear";
            var pending=new List<(int X,int Y)>();
            var invisible=new HashSet<string>();
            var layers=new StackPanel {Spacing=3};
            var info=Label(t["mapHint"],12,Muted);
            info.TextWrapping=TextWrapping.Wrap;
            int loaded=-1;
            void Render()
            {
                if (map.SelectedIndex<0) return;
                if (loaded!=map.SelectedIndex)
                {
                    var next=Decode(images[map.SelectedIndex],1600);
                    bitmap?.Dispose(); bitmap=next;
                    loaded=map.SelectedIndex; pending.Clear();
                }
                canvas.Children.Clear();
                var width=canvas.Width=760*zoom.Value;
                var height=canvas.Height=width*bitmap!.Size.Height/bitmap.Size.Width;
                Put(canvas,new Image {Source=bitmap,Width=width,Height=height,Stretch=Stretch.Fill,IsHitTestVisible=false},0,0);
                var features=index.Entries[page.Id].Info.Facts.Where(f=>f.Binding?.Geometry?.Image==images[loaded].Id).ToList();
                layers.Children.Clear();
                foreach(var group in features.GroupBy(f=>f.Binding!.Geometry!.Layer))
                {
                    var toggle=new CheckBox {Content=group.Key,IsChecked=!invisible.Contains(group.Key)};
                    toggle.IsCheckedChanged+=(_,_)=>
                    {
                        if (!invisible.Add(group.Key)) invisible.Remove(group.Key);
                        Render();
                    };
                    layers.Children.Add(toggle);
                    if (invisible.Contains(group.Key)) continue;
                    foreach(var f in group.Where(f=>index.Active(f,asOf)))
                    {
                        var feature=f;
                        var delFeature=ActionButton("×",()=>{
                            var before=index.Entries[page.Id].Info;
                            var after=before with { Facts=before.Facts.Where(x=>x.Id!=feature.Id).ToArray() };
                            if (scenario is Guid branch) work.Propose(branch,page.Id,after);
                            else SaveInfo(after);
                            index=work.Index(scenario);Render();
                        },"close",true);
                        delFeature.Padding=new Thickness(2);delFeature.MinHeight=22;
                        var fRow=GridOf("*,Auto","Auto",(Label("  · "+f.Name,12,Muted),0,0),(delFeature,1,0));
                        layers.Children.Add(fRow);
                        var g=f.Binding!.Geometry!;
                        var points=g.Points().Select(p=>new Point(p.X*width,p.Y*height)).ToList();
                        if (points.Count==0) continue;
                        var color=Brush.Parse(g.Color);
                        if (g.Shape=="region")
                            canvas.Children.Add(new Avalonia.Controls.Shapes.Polygon {Points=points,Fill=Brush.Parse("#4866ACFF"),
                                Stroke=color,StrokeThickness=2,IsHitTestVisible=false});
                        else for(int i=1;i<points.Count;i++) Stroke(canvas,points[i-1],points[i],color,g.Shape=="border"?4:2);
                        var text=f.Target is Guid id && index.Entries.TryGetValue(id,out var dest) ? dest.Title : f.Name;
                        var marker=ActionButton("● "+text,()=>
                        {
                            if (f.Target is Guid link && index.Entries.ContainsKey(link))
                            {
                                window.Close();
                                OpenTab(link);
                                if (page!.Blocks.Any(IsImage)) Dispatcher.UIThread.Post(()=>MapDialog(scenario));
                            }
                        });
                        marker.Background=Paper;
                        marker.Foreground=Accent;
                        ToolTip.SetTip(marker,f.Name+Period(f.Since,f.Until));
                        Put(canvas,marker,Math.Clamp(points[0].X-12,0,width-30),Math.Max(0,points[0].Y-17));
                    }
                }
                Point? prior=null;
                foreach(var point in pending)
                {
                    var p=new Point(width*point.X/10000,height*point.Y/10000);
                    if (prior is Point start) Stroke(canvas,start,p,Brushes.Gold);
                    Put(canvas,new Border {Width=10,Height=10,CornerRadius=new CornerRadius(5),Background=Brushes.Gold,IsHitTestVisible=false},p.X-5,p.Y-5);
                    prior=p;
                }
            }
            canvas.PointerPressed+=(_,args)=>
            {
                if (args.Source!=canvas || !args.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed) return;
                var p=args.GetPosition(canvas);
                if (shape.SelectedIndex==0) pending.Clear();
                pending.Add(((int)Math.Round(10000*p.X/canvas.Width),(int)Math.Round(10000*p.Y/canvas.Height)));
                Guard(Render);
            };
            zoom.ValueChanged+=(_,_)=>Guard(Render);
            map.SelectionChanged+=(_,_)=>Guard(Render);
            var save=ActionButton(t["save"],()=>
            {
                try
                {
                    var k=shape.SelectedIndex;
                    var name=title.Text?.Trim();
                    if (string.IsNullOrEmpty(name) || pending.Count<new[]{1,3,2,2}[k] || string.IsNullOrWhiteSpace(layer.Text))
                        throw new InvalidDataException(t["mapHint"]);
                    var geo=new GeometryData(images[loaded].Id,new[]{"marker","region","border","route"}[k],layer.Text,
                        string.Join(";",pending.Select(p=>$"{p.X},{p.Y}")),k==3?"#F2B24A":"#5CA2FC");
                    var id=target.Selected();
                    var fact=new Fact(Guid.NewGuid(),name,id==null ? layer.Text : "",id==null ? FieldType.Text : FieldType.Reference,
                        id,Since:Year(since),Until:Year(until),Binding:new(Geometry:geo));
                    if (!fact.Valid) throw new InvalidDataException(t["badFact"]);
                    var before=index.Entries[page.Id].Info;
                    var after=before with { Facts=[..before.Facts,fact] };
                    if (scenario is Guid branch) work.Propose(branch,page.Id,after);
                    else SaveInfo(after);
                    index=work.Index(scenario);
                    pending.Clear(); title.Text=""; info.Text=t["saved"]; Render();
                }
                catch(Exception ex) { info.Text=ex.Message; }
            },primary:true);
            var undoPoint=ActionButton(L("Son noktayı geri al","Undo point"),()=>{if(pending.Count>0){pending.RemoveAt(pending.Count-1);Render();}},"undo",true);
            window.KeyDown+=(_,e)=>{if(e.Key==Key.Back && pending.Count>0 && !title.IsFocused && !layer.IsFocused && !since.IsFocused && !until.IsFocused && !year.IsFocused){pending.RemoveAt(pending.Count-1);Render();e.Handled=true;}};
            var panel=new StackPanel {Spacing=8,Children={map,zoom,Input("asof",year),ActionButton(t["apply"],()=>
                {try {asOf=Year(year);Render();}catch(Exception ex){info.Text=ex.Message;}}),shape,title,layer,target.Box,
                Pair(Input("since",since),Input("until",until)),info,Row(save,undoPoint,ActionButton(t["clear"],()=>{pending.Clear();Render();})),
                Label(t["layers"],14,Ink,true),layers}};
            title.PlaceholderText=t["name"]; layer.PlaceholderText=t["layers"]; target.Box.PlaceholderText=t["target"];
            var layout=GridOf("*,16,245","*",(viewport,0,0),(new ScrollViewer {Content=panel},2,0));
            layout.Margin=new Thickness(14);
            window.Content=layout;
            Render();
            await window.ShowDialog(this);
            DrawInspector();
        }
        catch(Exception ex) {Error(ex.Message);}
        finally {bitmap?.Dispose();}
    }
}
