using Avalonia.Media.Imaging;

namespace Atrament;
internal sealed partial class Shell
{
    private (Presentation Layout,StyleFlags Style)? brush09;
    private (string,Action)[] ParagraphMenu()
    {
        var list=new List<(string,Action)>{
            (L("Paragraf ve dipnot","Paragraph and footnote"),()=>ParagraphDialog(activeBlock)),
            (L("Biçimi kopyala","Copy formatting"),()=>Paint(false)),
            (L("Biçimi uygula","Apply formatting"),()=>Paint(true)),
            (L("Blokları seç","Select blocks"),()=>BlockSelection(activeBlock))};
        foreach(var level in Enumerable.Range(1,6))list.Add(("H"+level+"    "+HostShortcutLabel("Ctrl+Alt+")+level,()=>Heading(activeBlock,level)));
        return list.ToArray();
    }
    private void SetBlock(int index,Block next)
    {
        if(page is not {ReadOnly:false})return;
        BlockTypes.Validate(next);
        var blocks=page.Blocks.ToArray();blocks[index]=next;Changed(page with {Blocks=blocks});ShowEditor(index);
    }
    private void Heading(int i,int level)
    {
        if(page is not {ReadOnly:false} || !DocumentCommands.Convertible(page.Blocks[i]))return;
        var b=page.Blocks[i];SetBlock(i,DocumentCommands.Convert(b,BlockTypes.Heading) with {Layout=(b.Layout??new()) with {Level=level}});
    }
    private void Paint(bool apply)
    {
        if(page is not {ReadOnly:false})return;
        int i=activeBlock;var b=page.Blocks[i];
        if(!DocumentCommands.Convertible(b))return;
        int lo=Math.Min(fields[i].SelectionStart,fields[i].SelectionEnd),hi=Math.Max(fields[i].SelectionStart,fields[i].SelectionEnd);
        if(!apply)
        {
            int p=Math.Min(lo,b.Text.Length-1);
            brush09=(b.Layout??new(),b.Spans.FirstOrDefault(x=>x.Start<=p&&x.End>p)?.Style??0);
            status.Text=L("Biçim kopyalandı","Format copied");return;
        }
        if(brush09 is not {} brush){Error(L("Önce biçimi kopyalayın","Copy formatting first"));return;}
        if(lo==hi){lo=0;hi=b.Text.Length;}
        var style=b.Layout??new();
        var middle=Paragraphs.Slice(b,lo,hi) with {Styles=brush.Style==0||hi==lo?null:[new(0,hi-lo,brush.Style)]};
        var styled=Paragraphs.Concat(Paragraphs.Concat(Paragraphs.Slice(b,0,lo),middle),Paragraphs.Slice(b,hi,b.Text.Length));
        SetBlock(i,styled with { Layout=style with {Align=brush.Layout.Align,After=brush.Layout.After,Leading=brush.Layout.Leading,Indent=brush.Layout.Indent}});
    }
    private void EditSynced(int index)
    {
        if(!Flush()||page is not {ReadOnly:false})return;
        var target=ToTarget(page.Blocks[index].References.Single());
        if(work!.ResolveBlock(target) is not {} found)throw new InvalidOperationException(t["lostTarget"]);
        var (owner,b)=found;
        if(owner.ReadOnly||!DocumentCommands.Convertible(b))throw new InvalidOperationException(L("Kaynak kilitli veya metin değil","Source locked or not text"));
        var text=Box(b.Text);text.AcceptsReturn=true;text.TextWrapping=TextWrapping.Wrap;text.MinHeight=170;
        Form(DisplayName(owner.Title),new StackPanel{Children={Label(L("Tüm canlı başvurular güncellenir","Updates all live references"),14,Accent),text}},()=>{
            var saved=work.EditLive(target,owner.Revision,text.Text??"");
            if(saved.Id==page.Id){CurrentHistory.Record(page);page=saved;}
            else histories.Remove(saved.Id);
            ShowEditor(index);RefreshList();return true;
        });
    }
    private Control NoteLabel(int index,string foot)
    {
        int n=page!.Blocks.Take(index+1).Count(x=>!string.IsNullOrEmpty(x.Layout?.Note));
        var label=Label($"{n}   {foot}",13,Muted);label.TextWrapping=TextWrapping.Wrap;label.Margin=new Thickness(10,0,0,7);
        return label;
    }
    private void ParagraphDialog(int i)
    {
        if(page is not {ReadOnly:false})return;
        var b=page.Blocks[i];var s=b.Layout??new();
        bool image=b.Kind==BlockTypes.File;
        if(!image&&!DocumentCommands.Convertible(b)){Error(t["paragraph"]);return;}
        var align=Choices([L("Sol","Left"),L("Orta","Center"),L("Sağ","Right"),L("İki yana","Justify")],s.Align);
        var indent=Box(s.Indent);var leading=Box(s.Leading);var after=Box(s.After);var width=Box(s.Width);
        var caption=Box(s.Caption);var note=Box(s.Note);var cite=Box(s.Citation);
        var panel=new StackPanel{Children={FieldRow(L("Hizalama","Alignment"),align)}};
        if(image){panel.Children.Add(FieldRow(L("Genişlik · 0 otomatik","Width · 0 auto"),width));panel.Children.Add(FieldRow(L("Resim yazısı","Caption"),caption));}
        else {
            panel.Children.Add(Pair(FieldRow(L("Girinti · px","Indent · px"),indent),FieldRow(L("Sonra · px","After · px"),after)));
            panel.Children.Add(FieldRow(L("Satır yüksekliği · %","Line height · %"),leading));
        }
        panel.Children.Add(FieldRow(L("Dipnot","Footnote"),note));
        panel.Children.Add(FieldRow(L("Kaynak · yazar, eser, yıl","Citation · author, title, year"),cite));
        Form(image?L("Görsel yerleşimi","Image layout"):L("Paragraf ve dipnot","Paragraph and footnote"),panel,()=>{
            var next=s with {Align=align.SelectedIndex,Indent=Int(indent),Leading=Int(leading),After=Int(after),Width=Int(width),
                Caption=caption.Text??"",Note=note.Text??"",Citation=cite.Text?.Trim()??""};
            SetBlock(i,b with {Layout=next});return true;
        });
    }
    private void Bibliography()
    {
        if(page is not {ReadOnly:false}||!Flush())return;
        var sources=page.Blocks.Select(b=>b.Layout?.Citation).Concat(page.Info.Facts.Select(f=>f.Source))
            .Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x!).Distinct().ToList();
        var research=work!.Index().Entries.Values.Where(e=>e.Meta.Role==Role.Research).ToList();
        var linked=page.Blocks.SelectMany(b=>b.References).Select(x=>x.Target).ToHashSet();
        var format=Choices([L("Numaralı","Numbered"),L("Alfabetik","Alphabetical")]);
        var list=new StackPanel{Children={format}};
        var opts=sources.Select(s=>new CheckBox {Content=s,IsChecked=true}).ToList();
        opts.AddRange(research.Select(e=>new CheckBox{Content=string.Join(". ",new[]{e.Title}.Concat(e.Info.Facts.Select(x=>x.Source)).Where(x=>x.Length>0).Distinct()),IsChecked=linked.Contains(e.Id)}));
        foreach(var opt in opts)list.Children.Add(opt);
        var extra=Box();extra.AcceptsReturn=true;extra.MinHeight=90;list.Children.Add(FieldRow(L("Ek kaynaklar · her satıra bir kaynak","Extra sources · one per line"),extra));
        Form(L("Kaynakça","Bibliography"),list,()=>{
            var items=opts.Where(x=>x.IsChecked==true).Select(x=>x.Content!.ToString()!).Concat((extra.Text??"").ReplaceLineEndings("\n").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)).Distinct().ToList();
            if(items.Count==0)return false;
            if(format.SelectedIndex==1)items.Sort(StringComparer.CurrentCultureIgnoreCase);
            var blocks=page.Blocks.ToList();var at=blocks.Count;
            blocks.Add(Block.New(BlockTypes.Heading) with {Text=L("Kaynakça","Bibliography")});
            blocks.AddRange(items.Select((x,i)=>Block.New() with {Text=(format.SelectedIndex==0?$"[{i+1}] ":"")+x}));
            Changed(page with {Blocks=blocks});ShowEditor(at);return true;
        });
    }
    private void Paged()
    {
        if(page==null||!Flush())return;
        var d=page.Info.Design??new();var w=Dialog09(L("Sayfalı görünüm","Paged view"),950,790);
        var header=Box(d.Header);var footer=Box(d.Footer);
        header.PlaceholderText=L("Üstbilgi","Header");footer.PlaceholderText=L("Altbilgi","Footer");
        var paper=Choices(["A4","Letter","A5"],d.PaperSize=="Letter"?1:d.PaperSize=="A5"?2:0);
        var pages=new StackPanel{Spacing=22,Margin=new Thickness(20),HorizontalAlignment=HorizontalAlignment.Center};
        var images=new List<Bitmap>();
        void RenderPages()
        {
            pages.Children.Clear();foreach(var img in images)img.Dispose();images.Clear();
            var (width,height)=paper.SelectedIndex switch {1=>(816,1056),2=>(560,794),_=>(794,1123)};
            int number=0,note=0;double used=0;
            StackPanel body=null!,notes=null!;
            TextBlock Text(string s,double size)=>new(){Text=s,FontSize=size,Foreground=Brushes.Black,TextWrapping=TextWrapping.Wrap};
            TextBlock RichText(string s,double size,IReadOnlyList<SpanStyle>? spans,bool bold)
            {
                var tb=new TextBlock{FontSize=size,Foreground=Brushes.Black,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal};
                if(spans==null||spans.Count==0||string.IsNullOrEmpty(s)){tb.Text=s;return tb;}
                tb.Inlines=new Avalonia.Controls.Documents.InlineCollection();
                int cursor=0;
                foreach(var sp in spans)
                {
                    if(sp.Start>=s.Length)break;
                    if(sp.Start>cursor)tb.Inlines.Add(new Avalonia.Controls.Documents.Run(s[cursor..sp.Start]));
                    int len=Math.Min(sp.Length,s.Length-sp.Start);
                    var run=new Avalonia.Controls.Documents.Run(s.Substring(sp.Start,len));
                    if(sp.Style.HasFlag(StyleFlags.Bold))run.FontWeight=FontWeight.Bold;
                    if(sp.Style.HasFlag(StyleFlags.Italic))run.FontStyle=FontStyle.Italic;
                    if(sp.Style.HasFlag(StyleFlags.Code))run.FontFamily=new FontFamily("Consolas");
                    if(sp.Style.HasFlag(StyleFlags.Highlight))run.Background=Brush.Parse("#FFF3B0");
                    var dec=new TextDecorationCollection();
                    if(sp.Style.HasFlag(StyleFlags.Underline))dec.Add(TextDecorations.Underline[0]);
                    if(sp.Style.HasFlag(StyleFlags.Strike))dec.Add(TextDecorations.Strikethrough[0]);
                    if(dec.Count>0)run.TextDecorations=dec;
                    tb.Inlines.Add(run);
                    cursor=sp.Start+len;
                }
                if(cursor<s.Length)tb.Inlines.Add(new Avalonia.Controls.Documents.Run(s[cursor..]));
                return tb;
            }
            void NewSheet(){
                number++;used=0;body=new StackPanel();notes=new StackPanel();
                var head=Text(header.Text??"",12);var tail=Text((footer.Text??"")+"      ·      "+number,12);
                tail.HorizontalAlignment=HorizontalAlignment.Right;
                pages.Children.Add(new Border {Width=width,Height=height,Background=Brushes.White,Padding=new Thickness(56,38),
                    Child=GridOf("*","40,*,Auto,32",(head,0,0),(body,0,1),(notes,0,2),(tail,0,3))});
            }
            NewSheet();
            void Add(string value,double size,Presentation? layout=null,bool bold=false,IReadOnlyList<SpanStyle>? spans=null)
            {
                var s=layout??new();var rest=value;
                var activeSpans=spans;
                if(s.Note!="")rest+="  ["+(++note)+"]";
                do {
                    var text=activeSpans is {Count:>0} && rest==value ? RichText(rest,size,activeSpans,bold) : Text(rest,size);
                    text.Margin=new Thickness(s.Indent,0,0,8+s.After);
                    text.LineHeight=size*s.Leading/100;text.TextAlignment=(TextAlignment)s.Align;
                    if(bold)text.FontWeight=FontWeight.SemiBold;
                    double Measure(){text.Measure(new Size(width-112,double.PositiveInfinity));return text.DesiredSize.Height;}
                    double remaining=height-148-used;
                    if(Measure()>remaining && used>0 && (Measure()<height-148||remaining<text.LineHeight+8+s.After)){NewSheet();continue;}
                    if(Measure()>remaining){
                        activeSpans=null;
                        text=Text(rest,size);text.Margin=new Thickness(s.Indent,0,0,8+s.After);
                        text.LineHeight=size*s.Leading/100;text.TextAlignment=(TextAlignment)s.Align;
                        if(bold)text.FontWeight=FontWeight.SemiBold;
                        int low=0,high=rest.Length;
                        while(low+1<high){int m=(low+high)/2;text.Text=rest[..m];if(Measure()<=remaining)low=m;else high=m;}
                        if(low>0&&low<rest.Length&&char.IsSurrogatePair(rest,low-1))low--;
                        int split=rest[..low].LastIndexOf(' ');if(split>low/2)low=split+1;
                        if(low<=0){if(used==0)throw new InvalidDataException("Page width");NewSheet();continue;}
                        text.Text=rest[..low];rest=rest[low..];
                    }else rest="";
                    used+=Measure();body.Children.Add(text);
                    if(rest.Length>0)NewSheet();
                }while(rest.Length>0);
                if(s.Note.Length>0){
                    var line=Text($"[{note}]  "+s.Note,12);line.Measure(new Size(width-112,double.PositiveInfinity));
                    if(used+line.DesiredSize.Height>height-148)NewSheet();
                    notes.Children.Add(line);used+=line.DesiredSize.Height;
                }
            }
            Add(page.Title,30,null,true);
            foreach(var b in page.Blocks){
                if(b.Kind==BlockTypes.File && Path.GetExtension(b.Text).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp"){
                    try{
                        using var input=new MemoryStream(work!.ReadAsset(b));var bitmap=Bitmap.DecodeToWidth(input,800);images.Add(bitmap);
                        var img=PreviewImage(b,bitmap);img.Measure(new Size(width-112,double.PositiveInfinity));
                        if(used+img.DesiredSize.Height>height-148)NewSheet();
                        body.Children.Add(img);used+=img.DesiredSize.Height;Add(b.Layout?.Caption??"",12,b.Layout);
                        continue;
                    }catch(ArgumentException){}
                }
                if(b.Kind==BlockTypes.Sheet)
                {
                    var sh=Sheet.Parse(b.Text);var calc=new Calculation(work!.LoadSheet);
                    var tbl=new Grid{ColumnSpacing=1,RowSpacing=1,Background=Brush.Parse("#CBD5E1"),Margin=new Thickness(0,6,0,10)};
                    for(int c=0;c<sh.Width;c++)tbl.ColumnDefinitions.Add(new ColumnDefinition(1,GridUnitType.Star));
                    for(int r=0;r<sh.Height;r++)
                    {
                        tbl.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                        for(int c=0;c<sh.Width;c++)
                        {
                            var cell=new Border{Background=r==0?Brush.Parse("#F1F5F9"):Brushes.White,Padding=new Thickness(6,4),
                                Child=Text(calc.Display(b.Id,r,c),12)};
                            Grid.SetRow(cell,r);Grid.SetColumn(cell,c);tbl.Children.Add(cell);
                        }
                    }
                    tbl.Measure(new Size(width-112,double.PositiveInfinity));
                    if(used+tbl.DesiredSize.Height>height-148 && used>0)NewSheet();
                    body.Children.Add(tbl);used+=tbl.DesiredSize.Height;
                    continue;
                }
                if(b.Kind==BlockTypes.Query || BlockTypes.IsCustom(b.Kind))continue;
                Add(b.Kind==BlockTypes.Reference?LiveText(b):b.Text,b.Kind==BlockTypes.Heading?30-2*(b.Layout?.Level??1):16,b.Layout,b.Kind==BlockTypes.Heading,b.Kind==BlockTypes.Reference?null:b.Spans);
            }
        }
        var refresh=ActionButton(L("Güncelle","Refresh"),RenderPages);
        var save=ActionButton(t["save"],()=>{
            SaveInfo(page.Info with {Design=d with {Header=header.Text??"",Footer=footer.Text??"",PaperSize=paper.SelectedItem!.ToString()!}});
            RenderPages();
        },primary:true);
        save.IsEnabled=!page.ReadOnly;
        var bar=GridOf("Auto,*,*,Auto,Auto","Auto",(paper,0,0),(header,1,0),(footer,2,0),(refresh,3,0),(save,4,0));
        bar.Margin=new Thickness(12);
        var scroll=new ScrollViewer{Content=pages,Background=Side,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto};
        w.Content=GridOf("*","Auto,*",(bar,0,0),(scroll,0,1));w.Closed+=(_,_)=>images.ForEach(x=>x.Dispose());
        RenderPages();_=w.ShowDialog(this);
    }
    private Image PreviewImage(Block b,Bitmap bitmap)=>new(){Source=bitmap,MaxHeight=340,Stretch=Stretch.Uniform,
        MaxWidth=b.Layout?.Width>0?b.Layout.Width:double.PositiveInfinity,HorizontalAlignment=b.Layout?.Align switch {0=>HorizontalAlignment.Left,2=>HorizontalAlignment.Right,_=>HorizontalAlignment.Center}};
}
