using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Controls.Shapes;
using System.Globalization;

namespace Atrament;

internal sealed partial class Shell
{
    private void Board(bool chart,EmbeddedViewSpec? source=null)
    {
        if(work==null||!Flush())return;
        var win=Dialog09(chart?L("Grafikler","Charts"):"Kanban",990,660);
        var model=work.Index();
        var names=model.Entries.Values.SelectMany(x=>x.Info.Facts).Where(Workspace.LaneField).Select(f=>f.Name).Distinct().Order().ToArray();
        var key=Box(source?.Property??names.FirstOrDefault()??L("Durum","Status"));
        var keys=Choices(names.Prepend(L("Özellik","Property")));
        keys.SelectionChanged+=(_,_)=>{if(keys.SelectedIndex>0)key.Text=keys.SelectedItem?.ToString();};
        var lanes=Box(source?.Lanes??L("Yapılacak, Devam ediyor, Bitti","To do, In progress, Done"));
        var filter=Box(source?.Filter??search.Text);filter.PlaceholderText=L("Filtre · type:Karakter","Filter · type:Character");
        var mode=Choices([L("Çubuk","Bar"),L("Çizgi","Line"),L("Pasta","Pie")]);
        if(source!=null)mode.SelectedIndex=Math.Clamp(source.ChartMode,0,2);
        var content=new ContentControl();
        var note=Label("",12,Muted);var empty=L("Atanmamış","Unassigned");
        void Refresh()
        {
            var name=key.Text?.Trim()??"";
            if(name=="")return;
            var entries=work.Index().Entries;
            var cards=work.List(View.Pages,filter.Text??"").Where(x=>!x.Folder && entries.ContainsKey(x.Id)).Select(x=>{
                var f=entries[x.Id].Info.Facts.Where(a=>a.Name==name).ToList();
                return (item:x,lane:f.FirstOrDefault()?.Value??"",edit:!x.Locked && (f.Count==0||f.Count==1&&Workspace.LaneField(f[0])));
            }).ToList();
            string Title(string s)=>s==""?empty:s;
            note.Text=chart?name+"   ·   "+cards.Count:L("Kartı sürükleyin veya sütun seçin. Değişiklik sayfa özelliğine kaydedilir.","Drag a card or choose a lane. This updates the page property.");
            if(chart){content.Content=Plot(cards.GroupBy(x=>x.lane).Select(g=>(Title(g.Key),(double)g.Count())).ToList(),mode.SelectedIndex);return;}
            var columns=Row();columns.Spacing=14;columns.VerticalAlignment=VerticalAlignment.Top;
            var values=lanes.Text!.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
                .Concat(cards.Select(c=>c.lane)).Prepend("").Distinct().ToList();
            var targets=new List<(Border Column,string Value)>();
            foreach(var lane in values)
            {
                var group=cards.Where(x=>x.lane==lane).ToList();
                var panel=new StackPanel{Spacing=8};
                panel.Children.Add(Label(Title(lane).TakeText(22)+"   "+group.Count,14,Accent,true));
                var column=new Border{Background=Side,CornerRadius=new CornerRadius(9),Padding=new Thickness(10),Width=228,
                    MinHeight=430,VerticalAlignment=VerticalAlignment.Top,Child=panel,BorderThickness=new Thickness(1)};
                targets.Add((column,lane));columns.Children.Add(column);
                foreach(var c in group)
                {
                    var id=c.item.Id;
                    void MoveTo(string value)
                    {
                        if(value==lane || !c.edit)return;
                        try{
                            var before=work.Load(id);
                            var saved=work.MoveCard(id,name,lane,value);
                            if(page?.Id==id){CurrentHistory.Record(before);page=saved;}
                            else histories.Remove(id);
                            Refresh();RefreshList();ShowEditor();
                        }catch(Exception ex){note.Text=ex.Message;}
                    }
                    var open=ActionButton(DisplayName(c.item.Title).TakeText(21),()=>{win.Close();OpenTab(id);});
                    var move=ActionButton(L("Taşı","Move"),()=>{},"expanded",true);
                    move.IsEnabled=c.edit;
                    Menu(move,values.Where(v=>v!=lane).Select(v=>(Title(v),(Action)(()=>MoveTo(v)))).ToArray());
                    var card=new Border{Background=Paper,CornerRadius=new CornerRadius(6),Padding=new Thickness(4),
                        Child=GridOf("*,Auto","Auto",(open,0,0),(move,1,0))};
                    panel.Children.Add(card);
                    Point? start=null;bool dragging=false;
                    card.AddHandler(PointerPressedEvent,(_,e)=>{if(c.edit&&e.GetCurrentPoint(card).Properties.IsLeftButtonPressed)start=e.GetPosition(columns);},RoutingStrategies.Tunnel);
                    card.AddHandler(PointerMovedEvent,(_,e)=>{
                        if(start is not Point p||!e.GetCurrentPoint(card).Properties.IsLeftButtonPressed||((Vector)(e.GetPosition(columns)-p)).Length<6)return;
                        e.Pointer.Capture(card);dragging=true;card.Opacity=.55;
                        foreach(var (col,_) in targets)col.BorderBrush=col.Bounds.Contains(e.GetPosition(columns))?Accent:Brushes.Transparent;
                    },RoutingStrategies.Tunnel);
                    card.AddHandler(PointerReleasedEvent,(_,e)=>{
                        start=null;if(!dragging)return;
                        dragging=false;e.Handled=true;card.Opacity=1;e.Pointer.Capture(null);
                        foreach(var (col,_) in targets)col.BorderBrush=Brushes.Transparent;
                        var at=targets.FindIndex(x=>x.Column.Bounds.Contains(e.GetPosition(columns)));
                        if(at>=0)MoveTo(targets[at].Value);
                    },RoutingStrategies.Tunnel);
                }
            }
            content.Content=columns;
        }
        var refresh=ActionButton(L("Göster","Show"),Refresh,primary:true);
        var embedBtn=ActionButton(L("Sayfaya göm","Embed"),()=>{
            if(page is not {ReadOnly:false} || string.IsNullOrWhiteSpace(key.Text))return;
            var spec=new EmbeddedViewSpec(chart?"chart":"kanban",key.Text.Trim(),lanes.Text??"",filter.Text??"",mode.SelectedIndex);
            win.Close();
            Insert(spec.AsBlock(),page.Blocks.Count);
        });
        embedBtn.IsVisible=page is {ReadOnly:false};
        var header=GridOf("Auto,*,*,2*,Auto,Auto","Auto",(keys,0,0),(key,1,0),(filter,2,0),(chart?mode:lanes,3,0),(refresh,4,0),(embedBtn,5,0));
        mode.SelectionChanged+=(_,_)=>Guard(Refresh);
        var body=GridOf("*","Auto,36,*",(header,0,0),(note,0,1),(new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto},0,2));
        body.Margin=new Thickness(18);win.Content=body;Refresh();_=win.ShowDialog(this);
    }
    private void SheetChart(int index)
    {
        if(!Flush()||page==null)return;
        var b=page.Blocks[index];var sheet=Sheet.Parse(b.Text);var calc=new Calculation(work!.LoadSheet);
        var labels=Enumerable.Range(0,sheet.Width).Select(i=>((char)('A'+i)).ToString()).ToArray();
        var x=Choices(labels);var y=Choices(labels,Math.Min(1,sheet.Width-1));var mode=Choices([L("Çubuk","Bar"),L("Çizgi","Line"),L("Pasta","Pie")]);
        var win=Dialog09(L("Grafik","Chart"));var host=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
        void Refresh(){
            var items=new List<(string,double)>();
            for(int r=0;r<sheet.Height;r++){
                var s=calc.Display(b.Id,r,y.SelectedIndex);
                if((double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||double.TryParse(s,NumberStyles.Float,CultureInfo.CurrentCulture,out n))&&double.IsFinite(n))
                    items.Add((calc.Display(b.Id,r,x.SelectedIndex),n));
            }
            host.Content=Plot(items,mode.SelectedIndex);
        }
        var grid=GridOf("*","Auto,*",(Row(Label("X"),x,Label("Y"),y,mode,ActionButton(L("Göster","Show"),Refresh,primary:true)),0,0),(host,0,1));
        grid.Margin=new Thickness(20);win.Content=grid;Refresh();_=win.ShowDialog(this);
    }
    private Control Plot(List<(string Key,double N)> data,int type)
    {
        if(data.Count==0)return Label(t["none"],16,Muted);
        var max=Math.Max(0,data.Max(d=>d.N));var min=Math.Min(0,data.Min(d=>d.N));
        var colors=new[]{"#6B9FE2","#39B0A1","#D69C52","#BF7FB2","#DA796B","#879B5D"};
        if(type==2&&(min<0||max==0))return Label(L("Pasta için pozitif değerler gerekli","Pie requires positive values"));
        var canvas=new Canvas{Height=Math.Max(410,type==2?data.Count*30+30:0),Width=type==2?720:Math.Max(650,data.Count*100+55)};
        void Put(Control c,double x,double y){Canvas.SetLeft(c,x);Canvas.SetTop(c,y);canvas.Children.Add(c);}
        double Y(double n)=>330-270*(n-min)/Math.Max(1e-18,max-min);
        var angle=-Math.PI/2;var sum=data.Sum(x=>x.N);Point? prior=null;
        if(type!=2)Put(new Border{Width=canvas.Width,Height=1,Background=Muted},0,Y(0));
        for(int i=0;i<data.Count;i++){
            var (k,n)=data[i];var color=Brush.Parse(colors[i%colors.Length]);
            if(type==2){
                var arc=Math.Tau*n/sum;
                var poly=new Polygon{Fill=color};poly.Points.Add(new Point(185,190));
                for(int j=0;j<=160;j++)poly.Points.Add(new Point(185+145*Math.Cos(angle+arc*j/160),190+145*Math.Sin(angle+arc*j/160)));
                angle+=arc;Put(poly,0,0);Put(Label("●  "+k.TakeText(26)+"   "+n.ToString("G5"),15,color,true),380,20+i*30);continue;
            }
            double x=60+i*100,y=Y(n);
            if(type==0)Put(new Border{Background=color,Width=50,Height=Math.Max(1,Math.Abs(Y(0)-y)),CornerRadius=new CornerRadius(4)},x-25,Math.Min(y,Y(0)));
            else{
                if(prior is Point p)Put(new Line{StartPoint=p,EndPoint=new Point(x,y),Stroke=Accent,StrokeThickness=2},0,0);
                Put(new Ellipse{Fill=Accent,Width=10,Height=10},x-5,y-5);prior=new Point(x,y);
            }
            Put(Label(n.ToString("G5"),13,Ink,true),x-17,y+(n<0?4:-24));Put(Label(k.TakeText(11),12,Muted),x-30,365);
        }
        return canvas;
    }
}
