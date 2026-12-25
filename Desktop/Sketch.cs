using Drawing=Atrament.Core.Drawing;
using Path=System.IO.Path;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;

namespace Atrament;

internal sealed partial class Shell
{
    private void CanvasDialog(int index)
    {
        if(!Flush()||page==null||work==null||index<0||index>=page.Blocks.Count)return;
        var b=page.Blocks[index];var style=b.Layout??new();bool writable=!page.ReadOnly;
        Drawing drawing=style.Canvas??new([],[],[]);
        var history=new Stack<Drawing>();
        var redoStack=new Stack<Drawing>();
        var pages=work.List().ToList();var titles=pages.ToDictionary(x=>x.Id,x=>DisplayName(x.Title));
        var window=Dialog09(L("Tuval","Canvas")+"  ·  "+page.Title,1080,740);
        var canvas=new Canvas{Width=Math.Max(3200,drawing.Cards.Select(c=>c.X+430).Concat(drawing.Ink.SelectMany(l=>l.XY.Where((_,i)=>i%2==0).Select(x=>x+100))).DefaultIfEmpty().Max()),Height=Math.Max(2200,drawing.Cards.Select(c=>c.Y+280).Concat(drawing.Ink.SelectMany(l=>l.XY.Where((_,i)=>i%2==1).Select(y=>y+100))).DefaultIfEmpty().Max()),Background=Side,ClipToBounds=true};
        var host=new LayoutTransformControl{Child=canvas};
        var scroll=new ScrollViewer{Content=host,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
        var name=Box();name.Width=155;name.PlaceholderText=L("Not veya etiket","Note or label");
        var target=Choices(pages.Select(x=>DisplayName(x.Title)).Prepend("—"));target.Width=140;
        var tools=Choices([L("Taşı","Move"),L("Kalem","Pen"),L("Bağla","Connect"),L("Sil","Erase"),L("Not bırak","Place note")]);
        var colors=new[]{"#4388D5","#E07854","#29A683","#AE73CA","#D8A23B","#272931"};
        var palette=Choices([L("Mavi","Blue"),L("Mercan","Coral"),L("Yeşil","Green"),L("Mor","Purple"),L("Sarı","Yellow"),L("Siyah","Black")]);
        var thick=Choices(["2 px","4 px","8 px"]);
        var tip=Label(L("Kartı sürükleyin. Bağla ile iki kart seçin. Çizgiler yalnızca bu tuvalde görünür.","Drag cards. Connect two by clicking each. Lines are visual only."),12,Muted);
        Bitmap? image=null;
        if(b.Kind==BlockTypes.File && Path.GetExtension(b.Text).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp"){
            using var input=new MemoryStream(work.ReadAsset(b));image=Bitmap.DecodeToWidth(input,900);
        }
        var zoom=Choices(["40%","70%","100%","150%","200%"],2);
        double zoomScale=1;
        void ApplyZoom(double z){zoomScale=Math.Clamp(z,.25,3);host.LayoutTransform=new ScaleTransform(zoomScale,zoomScale);}
        zoom.SelectionChanged+=(_,_)=>ApplyZoom(new[]{.4,.7,1,1.5,2}[zoom.SelectedIndex]);
        scroll.AddHandler(PointerWheelChangedEvent,(_,e)=>{
            if(!e.KeyModifiers.HasFlag(PrimaryModifier))return;
            e.Handled=true;ApplyZoom(zoomScale*(e.Delta.Y>0?1.15:.87));
        },Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Guid? first=null;Point? drag=null;Tile? picked=null;Border? moving=null;
        Polyline? stroke=null;
        void Display()
        {
            canvas.Children.Clear();first=null;
            if(image!=null){
                var bg=new Image{Source=image,Width=900,IsHitTestVisible=false};
                canvas.Height=Math.Max(canvas.Height,100+image.Size.Height*900/image.Size.Width);canvas.Children.Add(bg);
            }
            var byId=drawing.Cards.ToDictionary(c=>c.Id);
            foreach(var l in drawing.Lines){
                var a=byId[l.Start];var z=byId[l.End];
                var line=new Line{StartPoint=new(a.X+90,a.Y+44),EndPoint=new(z.X+90,z.Y+44),Stroke=Muted,StrokeThickness=4};
                line.PointerPressed+=(_,e)=>{if(writable&&tools.SelectedIndex==3){e.Handled=true;Commit(drawing with {Lines=drawing.Lines.Except([l]).ToArray()});}};
                canvas.Children.Add(line);
            }
            foreach(var ink in drawing.Ink){
                var line=new Polyline{Stroke=Brush.Parse(ink.Color),StrokeThickness=ink.Thickness};
                for(int i=0;i<ink.XY.Length;i+=2)line.Points.Add(new Point(ink.XY[i],ink.XY[i+1]));
                line.PointerPressed+=(_,e)=>{if(writable&&tools.SelectedIndex==3){e.Handled=true;Commit(drawing with {Ink=drawing.Ink.Except([ink]).ToArray()});}};
                canvas.Children.Add(line);
            }
            foreach(var card in drawing.Cards){
                var content=new StackPanel{Spacing=4};
                if(card.Page is Guid id){
                    var link=ActionButton("↗ "+titles.GetValueOrDefault(id,t["missing"]).TakeText(17),()=>{
                        if(!titles.ContainsKey(id))return;
                        if(writable)Save();window.Close();Jump(new(id,card.Block??Guid.Empty));
                    });
                    content.Children.Add(link);
                }
                var value=card.Label;
                if(card.Page is Guid source && card.Block is Guid block && work.ResolveBlock(new(source,block)) is {} live)value=live.Item2.Text.TakeText(180);
                var text=Label(value,14,Ink);text.TextWrapping=TextWrapping.Wrap;content.Children.Add(text);
                var tile=new Border{Child=content,Width=180,MinHeight=88,Background=Paper,CornerRadius=new CornerRadius(9),
                    BorderThickness=new Thickness(2),Padding=new Thickness(10),BorderBrush=Brush.Parse(colors[Math.Clamp(card.Tint,0,5)])};
                Canvas.SetLeft(tile,card.X);Canvas.SetTop(tile,card.Y);
                tile.PointerPressed+=(_,e)=>{
                    if(!writable || !e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed)return;
                    switch(tools.SelectedIndex){
                        case 0:drag=e.GetPosition(canvas);picked=card;moving=tile;e.Pointer.Capture(canvas);break;
                        case 2:
                            if(first==null){first=card.Id;tile.Background=Tint;}
                            else if(first.Value!=card.Id)Commit(drawing with {Lines=[..drawing.Lines,new Wire(first.Value,card.Id)]});
                            break;
                        case 3:Commit(drawing with {Cards=drawing.Cards.Except([card]).ToArray(),
                            Lines=drawing.Lines.Where(l=>l.Start!=card.Id&&l.End!=card.Id).ToArray()});break;
                        default:return;
                    }
                    e.Handled=true;
                };
                canvas.Children.Add(tile);
            }
        }
        void Commit(Drawing next){history.Push(drawing);redoStack.Clear();drawing=next;Display();}
        void Save(){if(writable&&drawing!=style.Canvas)SetBlock(index,b with {Layout=style with {Canvas=drawing}});}
        void Add(Point p,bool fromBlock=false)
        {
            Guid? id=target.SelectedIndex>0?pages[target.SelectedIndex-1].Id:null;
            var label=name.Text??"";
            if(fromBlock && pendingTarget is {} refTarget && work.ResolveBlock(refTarget) is {} src){
                id=src.Item1.Id;label=src.Item2.Text.TakeText(100);
            }else if(fromBlock || id==null&&string.IsNullOrWhiteSpace(label)){tip.Text=L("Not yazın veya hedef seçin.","Enter a note or choose a target.");return;}
            Commit(drawing with {Cards=[..drawing.Cards,new Tile(Guid.NewGuid(),p.X,p.Y,label,id,fromBlock?pendingTarget?.Block:null,palette.SelectedIndex)]});
            name.Text="";target.SelectedIndex=0;
        }
        canvas.PointerPressed+=(_,e)=>{
            if(!writable||!e.GetCurrentPoint(canvas).Properties.IsLeftButtonPressed)return;
            var p=e.GetPosition(canvas);
            if(tools.SelectedIndex==4){Add(p);return;}
            if(tools.SelectedIndex!=1)return;
            stroke=new Polyline{Stroke=Brush.Parse(colors[palette.SelectedIndex]),StrokeThickness=2<<thick.SelectedIndex};
            stroke.Points.Add(p);canvas.Children.Add(stroke);e.Pointer.Capture(canvas);e.Handled=true;
        };
        canvas.PointerMoved+=(_,e)=>{
            var p=e.GetPosition(canvas);
            if(stroke!=null)stroke.Points.Add(p);
            if(moving!=null&&picked!=null&&drag is Point a){
                Canvas.SetLeft(moving,Math.Clamp(picked.X+p.X-a.X,0,canvas.Width-180));
                Canvas.SetTop(moving,Math.Clamp(picked.Y+p.Y-a.Y,0,canvas.Height-90));
            }
        };
        canvas.PointerReleased+=(_,e)=>{
            if(stroke!=null){
                stroke.Points.Add(e.GetPosition(canvas));
                var ink=new PenLine(colors[palette.SelectedIndex],stroke.StrokeThickness,stroke.Points.SelectMany(p=>new[]{p.X,p.Y}).ToArray());
                stroke=null;Commit(drawing with {Ink=[..drawing.Ink,ink]});
            }
            if(moving!=null && picked!=null){
                var next=picked with {X=Canvas.GetLeft(moving),Y=Canvas.GetTop(moving)};
                moving=null;drag=null;picked=null;
                Commit(drawing with {Cards=drawing.Cards.Select(c=>c.Id==next.Id?next:c).ToArray()});
            }
            if(e.Pointer.Captured==canvas)e.Pointer.Capture(null);
        };
        Point Center()=>new((scroll.Offset.X+65+(drawing.Cards.Length%4)*38)/new[]{.4,.7,1,1.5,2}[zoom.SelectedIndex],
            (scroll.Offset.Y+55+(drawing.Cards.Length%4)*40)/new[]{.4,.7,1,1.5,2}[zoom.SelectedIndex]);
        var bar=new WrapPanel{IsEnabled=writable,Children={tools,palette,thick,name,target,ActionButton(L("+ Kart","+ Card"),()=>Add(Center()),primary:true),
            ActionButton(L("↘ Genişlet","↘ Expand"),()=>{canvas.Width+=1200;canvas.Height+=900;}),
            ActionButton(L("+ Hedef","+ Target"),()=>Add(Center(),true)),
            ActionButton(t["undo"],()=>{if(history.TryPop(out var prior)){redoStack.Push(drawing);drawing=prior;Display();}},"undo",true),
            ActionButton(t["redo"],()=>{if(redoStack.TryPop(out var next)){history.Push(drawing);drawing=next;Display();}},"redo",true)}};
        var save=ActionButton(t["save"],()=>{Save();window.Close();},primary:true);save.IsEnabled=writable;
        var foot=GridOf("Auto,*,Auto","Auto",(zoom,0,0),(tip,1,0),(save,2,0));foot.Margin=bar.Margin=new Thickness(10);
        window.Content=GridOf("*","Auto,*,Auto",(bar,0,0),(scroll,0,1),(foot,0,2));
        window.Closed+=(_,_)=>image?.Dispose();Display();_=window.ShowDialog(this);
    }
}
