using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Media.Imaging;
using Docnet.Core;
using Docnet.Core.Models;
using System.Runtime.InteropServices;

namespace Atrament;

internal sealed partial class Shell
{
    internal static void IndexPdfAsset(Workspace workspace, string hash, byte[] pdfBytes)
    {
        if (workspace.IsReadOnly || string.IsNullOrWhiteSpace(hash) || pdfBytes.Length == 0) return;
        try
        {
            using var pdf = DocLib.Instance.GetDocReader(pdfBytes, new PageDimensions(600, 800));
            int pages = Math.Min(pdf.GetPageCount(), 500);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < pages && sb.Length < 2_000_000; i++)
            {
                using var reader = pdf.GetPageReader(i);
                var pageText = reader.GetText().TrimEnd('\0').Trim();
                if (pageText.Length > 0) sb.AppendLine(pageText);
            }
            if (sb.Length > 0) workspace.IndexAssetText(hash, sb.ToString());
        }
        catch { }
    }

    private async void PdfView(Block block,string locator="")
    {
        if(!Flush())return;
        Bitmap? bitmap=null;
        try
        {
            var pdfBytes = work!.ReadAsset(block);
            if (block.Asset != null && work.ReadAssetText(block.Asset) == null)
                IndexPdfAsset(work, block.Asset, pdfBytes);
            using var pdf=DocLib.Instance.GetDocReader(pdfBytes,new PageDimensions(1000,1400));
            var parts=locator.Split(':');
            int count=pdf.GetPageCount();
            int number=parts.Length>1 && int.TryParse(parts[1],out var n)?Math.Clamp(n,1,count):1;
            var window=new Window {Title=block.Text,Width=980,Height=745,MinWidth=720,MinHeight=480,
                Background=Paper,RequestedThemeVariant=RequestedThemeVariant,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var caption=Label("",14,Accent,true);
            var error=Label("",12,Muted);error.TextWrapping=TextWrapping.Wrap;
            var paper=new Canvas {Background=Brushes.White};
            var scroll=new ScrollViewer {Content=paper,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto};
            var mode=Choices([t["highlight"],t["underline"],t["pdfNote"]]);
            var note=Box();note.PlaceholderText=t["pdfNote"];
            var text=new TextBox {IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=142,ClearSelectionOnLostFocus=false};
            var marks=new StackPanel {Spacing=5};
            var hint=Label(t["pdfHint"],13,Muted);hint.TextWrapping=TextWrapping.Wrap;
            Point? anchor=null;
            Border? preview=null;
            void SetTarget(PdfMark? mark)
            {
                TakeTarget(block,"pdf:"+number+(mark==null?"":":"+mark.Id));
                window.Close();
            }
            void Paint(Rect rect,string kind,bool selected)
            {
                var box=new Border {Width=rect.Width,Height=kind=="underline"?3:rect.Height,IsHitTestVisible=false,
                    Background=Brush.Parse(kind switch {"highlight"=>"#65FFDB25","underline"=>"#E0486DAD",_=>"#60538FE6"}),
                    BorderThickness=new Thickness(selected?2:0),BorderBrush=Brushes.Blue};
                Canvas.SetLeft(box,rect.X);Canvas.SetTop(box,kind=="underline"?rect.Bottom-3:rect.Y);
                paper.Children.Add(box);
                if(selected)Dispatcher.UIThread.Post(()=>scroll.Offset=new Vector(0,Math.Max(0,rect.Top-60)),DispatcherPriority.Loaded);
            }
            void Render()
            {
                using var reader=pdf.GetPageReader(number-1);
                int w=reader.GetPageWidth(),h=reader.GetPageHeight();
                if(w<=0 || h<=0 || (long)w*h>16000000)throw new InvalidDataException();
                var pixels=reader.GetImage();
                if(pixels.Length!=w*h*4)throw new InvalidDataException();
                var handle=GCHandle.Alloc(pixels,GCHandleType.Pinned);
                Bitmap image;
                try{image=new Bitmap(PixelFormat.Bgra8888,AlphaFormat.Unpremul,handle.AddrOfPinnedObject(),new PixelSize(w,h),new Vector(96,96),w*4);}
                finally{handle.Free();}
                paper.Children.Clear();bitmap?.Dispose();bitmap=image;
                paper.Width=650;paper.Height=650d*h/w;
                paper.Children.Add(new Image {Source=bitmap,Width=paper.Width,Height=paper.Height,IsHitTestVisible=false});
                text.Text=reader.GetText().TrimEnd('\0');
                caption.Text=number+" / "+count;
                marks.Children.Clear();scroll.Offset=default;
                foreach(var mark in work.Marks(block.Id,number))
                {
                    var rect=new Rect(mark.X*paper.Width,mark.Y*paper.Height,mark.Width*paper.Width,mark.Height*paper.Height);
                    var selected=parts.Length>2 && parts[2]==mark.Id.ToString();
                    Paint(rect,mark.Kind,selected);
                    var content=Label(string.Join(" · ",new[]{t[mark.Kind=="comment"?"pdfNote":mark.Kind],mark.Note,mark.Quote}.Where(x=>x!="")),13,selected?Accent:Ink);
                    content.TextWrapping=TextWrapping.Wrap;
                    marks.Children.Add(GridOf("*,Auto","Auto",(content,0,0),(ActionButton(t["copyTarget"],()=>SetTarget(mark),"linked",true),1,0)));
                }
            }
            Rect Area(Point from,Point to)=>new Rect(from,new Point(Math.Clamp(to.X,0,paper.Width),Math.Clamp(to.Y,0,paper.Height))).Normalize();
            paper.PointerPressed+=(_,e)=>
            {
                if(page!.ReadOnly || !e.GetCurrentPoint(paper).Properties.IsLeftButtonPressed)return;
                anchor=e.GetPosition(paper);e.Pointer.Capture(paper);
                preview=new Border {Background=Tint,BorderBrush=Accent,BorderThickness=new Thickness(1),IsHitTestVisible=false};
                paper.Children.Add(preview);
            };
            paper.PointerMoved+=(_,e)=>
            {
                if(anchor is not Point start || preview==null)return;
                var rect=Area(start,e.GetPosition(paper));
                Canvas.SetLeft(preview,rect.X);Canvas.SetTop(preview,rect.Y);preview.Width=rect.Width;preview.Height=rect.Height;
            };
            paper.PointerReleased+=(_,e)=>
            {
                if(anchor is not Point start || preview==null)return;
                anchor=null;e.Pointer.Capture(null);paper.Children.Remove(preview);preview=null;
                var rect=Area(start,e.GetPosition(paper));
                if(rect.Width<2 || rect.Height<2)return;
                try
                {
                    var kind=new[]{"highlight","underline","comment"}[mode.SelectedIndex];
                    work.AddMark(new(Guid.NewGuid(),block.Id,number,kind,rect.X/paper.Width,rect.Y/paper.Height,
                        rect.Width/paper.Width,rect.Height/paper.Height,note.Text??"",text.SelectedText??""));
                    note.Text="";Render();
                }
                catch(Exception ex){error.Text=ex.Message;}
            };
            var controls=new StackPanel {Spacing=9,Margin=new Thickness(12),Children={
                Row(ActionButton("←",()=>{if(number>1){number--;Render();}}),caption,ActionButton("→",()=>{if(number<count){number++;Render();}})),
                ActionButton(t["pdfPage"],()=>SetTarget(null),"linked"),text,hint,mode,note,error,marks}};
            mode.IsVisible=note.IsVisible=hint.IsVisible=!page!.ReadOnly;
            window.Content=GridOf("*,264","*",(scroll,0,0),(new ScrollViewer {Content=controls},1,0));
            Render();await window.ShowDialog(this);
        }
        catch(Exception ex){Error(ex.Message);}
        finally{bitmap?.Dispose();}
    }
}
