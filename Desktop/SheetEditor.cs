using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace Atrament;

internal sealed partial class Shell
{
    private sealed record GridState(Sheet Sheet,TextBox[,] Cells);
    private readonly Dictionary<Guid,GridState> grids=[];

    private string CellHelp(string address,string result,string raw)
    {
        string reason=result switch
        {
            "#REF!"=>L("Başvurulan hücre silinmiş veya geçersiz.","Referenced cell was deleted or is unavailable."),
            "#DIV/0!"=>L("Bölen sıfır veya boş.","The divisor is zero or blank."),
            "#CYCLE!"=>L("Döngüsel başvuru var.","Circular reference."),
            "#VALUE!"=>L("Değer sayıya dönüştürülemedi.","Value cannot be read as a number."),
            "#FORMULA!"=>L("Formülü ve parantezleri kontrol edin.","Check the formula and parentheses."),
            "#NAME?"=>L("İşlev adı tanınmıyor.","Unknown function name."),
            "#LIMIT!"=>L("Hesaplama sınırına ulaşıldı.","Calculation limit reached."),
            "#NUM!"=>L("Sayı aralık dışında.","Number out of range."),
            _=>""
        };
        return address+"   "+(reason==""?"":result+" · "+reason+"   ")+"ƒx   "+raw;
    }
    private void RefreshSheets()
    {
        if (grids.Count==0) return;
        var calc=new Calculation(id=>grids.TryGetValue(id,out var live) ? live.Sheet : work!.LoadSheet(id));
        foreach (var (id,state) in grids)
        {
            for (int r=0;r<state.Sheet.Height;r++)
            for (int c=0;c<state.Sheet.Width;c++)
            {
                var box=state.Cells[r,c];
                if (box.IsFocused) continue;
                var result=calc.Display(id,r,c);
                if (box.Text!=result) box.Text=result;
                box.Foreground=result.StartsWith('#') ? Brush.Parse(dark ? "#FFAB9D" : "#9A2621") : Ink;
                ToolTip.SetTip(box,state.Sheet[r,c].StartsWith('=') ? CellHelp(Sheet.Address(r,c),result,state.Sheet[r,c]) : null);
            }
        }
    }

    private Control SheetEditor(int index,int stamp)
    {
        var block=page!.Blocks[index];
        var sheet=Sheet.Parse(block.Text);
        bool locked=page.ReadOnly || !Enabled(Modules.Sheets);
        var cells=new TextBox[sheet.Height,sheet.Width];
        grids[block.Id]=new(sheet,cells);
        int row=0,col=0;
        var statusLine=Label(locked ? t["disabledSheet"] : t["sheetHint"]+"  ·  "+1234.56m.ToString("N2"),12,Muted);
        statusLine.TextWrapping=TextWrapping.Wrap;
        var grid=new Grid { ColumnSpacing=1,RowSpacing=1,Background=Rule,HorizontalAlignment=HorizontalAlignment.Left };
        grid.ColumnDefinitions.Add(new ColumnDefinition(36,GridUnitType.Pixel));
        grid.RowDefinitions.Add(new RowDefinition(26,GridUnitType.Pixel));
        void Header(string title,int r,int c)
        {
            var label=Label(title,12,Muted,true);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            var border=new Border { Background=Side,Child=label };
            Grid.SetRow(border,r);
            Grid.SetColumn(border,c);
            grid.Children.Add(border);
        }
        void Store(Sheet value,bool resize,bool? changeRow=null,int at=0,int delta=0)
        {
            if (generation!=stamp || locked) return;
            var blocks=page.Blocks.ToArray();
            var styles=block.CellStyles;
            if(changeRow is bool rows && styles!=null)
            {
                int Position(CellStyle s)=>rows?s.Row:s.Column;
                styles=styles.Where(s=>delta>0 || Position(s)!=at)
                    .Select(s=>Position(s)<at?s:rows?s with {Row=s.Row+delta}:s with {Column=s.Column+delta}).ToArray();
            }
            blocks[index]=block with { Text=value.ToString(), CellStyles=styles };
            Changed(page with { Blocks=blocks });
            if (resize) ShowEditor(index);
            else RefreshSheets();
        }

        Header("",0,0);
        for (var c=0;c<sheet.Width;c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(115,GridUnitType.Pixel));
            Header(((char)('A'+c)).ToString(),0,c+1);
        }
        for (var i=0;i<sheet.Height;i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(34,GridUnitType.Pixel));
            Header((i+1).ToString(),i+1,0);
            for (var j=0;j<sheet.Width;j++)
            {
                int r=i,c=j;
                var cell=new TextBox { FontSize=14,IsReadOnly=locked,Background=Paper,Foreground=Ink,CornerRadius=new CornerRadius(0),
                    Padding=new Thickness(6,3),BorderThickness=new Thickness(0),IsUndoEnabled=false,
                    VerticalContentAlignment=VerticalAlignment.Center,MaxLength=2048 };
                cell.SelectionBrush=dark?Brush.Parse("#435F88"):Brush.Parse("#B6D7FF");
                cell.SelectionForegroundBrush=dark?Brushes.White:Brushes.Black;
                cell.Resources["TextControlBackgroundFocused"]=Tint;
                cell.Resources["TextControlBackgroundPointerOver"]=Paper;
                cell.Resources["TextControlForegroundFocused"]=Ink;
                cell.Resources["TextControlForegroundPointerOver"]=Ink;
                cell.Resources["TextControlBorderBrushFocused"]=Accent;
                cell.Resources["TextControlBorderBrushPointerOver"]=Rule;
                if(block.CellStyles?.FirstOrDefault(s=>s.Row==r && s.Column==c) is {} style)
                {
                    if(style.Style.HasFlag(StyleFlags.Bold))cell.FontWeight=FontWeight.Bold;
                    if(style.Style.HasFlag(StyleFlags.Italic))cell.FontStyle=FontStyle.Italic;
                    if(style.Style.HasFlag(StyleFlags.Highlight))cell.Background=Tint;
                    if((style.Style&(StyleFlags.Underline|StyleFlags.Strike))!=0)
                    {
                        RichPresenter.Attach(cell,Block.New());
                        void Decorate()=>ApplySpans(cell,Block.New() with {Styles=cell.Text is {Length:>0} text?[new SpanStyle(0,text.Length,style.Style)]:[]});
                        cell.Loaded+=(_,_)=>Decorate();
                        cell.TextChanging+=(_,_)=>Decorate();
                    }
                }
                Avalonia.Automation.AutomationProperties.SetName(cell,Sheet.Address(r,c));
                cells[r,c]=cell;
                var cellMenu=new ContextMenu {Items={
                    CommandItem(t["copyTarget"]+" · "+Sheet.Address(r,c),()=>TakeTarget(block,Sheet.Address(r,c))),
                    CommandItem(t["copyRange"],()=>RangeDialog(sheet,r,c)),
                    CommandItem(t["copy"],cell.Copy),
                    CommandItem(t["paste"],()=>{if(!locked) PasteGrid(cell,sheet,r,c,s=>Store(s,true));})}};
                if(!locked)
                {
                    cellMenu.Items.Add(new Separator());
                    if(sheet.Height<Sheet.MaxRows)cellMenu.Items.Add(CommandItem(L("Üste satır ekle","Insert row above"),()=>Store(sheet.InsertRow(r),true,true,r,1)));
                    if(sheet.Height>1)cellMenu.Items.Add(CommandItem(L("Satırı sil","Delete row"),()=>Store(sheet.DeleteRow(r),true,true,r,-1)));
                    if(sheet.Width<Sheet.MaxColumns)cellMenu.Items.Add(CommandItem(L("Sola sütun ekle","Insert column left"),()=>Store(sheet.InsertColumn(c),true,false,c,1)));
                    if(sheet.Width>1)cellMenu.Items.Add(CommandItem(L("Sütunu sil","Delete column"),()=>Store(sheet.DeleteColumn(c),true,false,c,-1)));
                }
                cell.ContextMenu=cellMenu;

                Grid.SetColumn(cell,c+1);
                Grid.SetRow(cell,r+1);
                grid.Children.Add(cell);
                var writing=false;
                cell.GotFocus+=(_,_)=>
                {
                    if (generation!=stamp) return;
                    row=r; col=c; activeBlock=index; titleWasActive=false;CurrentStyle();
                    var result=cell.Text??"";
                    cell.BorderThickness=new Thickness(1.5);
                    cell.BorderBrush=Accent;
                    writing=true;
                    cell.Text=sheet[r,c];
                    cell.SelectAll();
                    writing=false;
                    statusLine.Text=CellHelp(Sheet.Address(r,c),result,sheet[r,c]);
                };
                cell.PropertyChanged+=(_,e)=>
                {
                    if (e.Property!=TextBox.TextProperty || !cell.IsFocused || writing || locked || stamp!=generation) return;
                    var raw=(cell.Text??"").ReplaceLineEndings(" ").Replace('\t',' ');
                    if (raw==sheet[r,c]) return;
                    sheet[r,c]=raw;
                    statusLine.Text=Sheet.Address(r,c)+"     ƒx    "+raw;
                    Store(sheet,false);
                };
                cell.LostFocus+=(_,_)=>{ cell.BorderThickness=new Thickness(0); if (stamp==generation) RefreshSheets(); };
                cell.AddHandler(KeyDownEvent,(_,e)=>
                {
                    if (generation!=stamp || page.ReadOnly) return;
                    if(e.Key==Key.V && e.KeyModifiers==PrimaryModifier && !locked)
                    { e.Handled=true;PasteGrid(cell,sheet,r,c,s=>Store(s,true));return; }
                    if (e.Key==Key.Enter && e.KeyModifiers==PrimaryModifier ||
                        e.Key==Key.Tab && e.KeyModifiers==KeyModifiers.None && r==sheet.Height-1 && c==sheet.Width-1 ||
                        e.Key==Key.Down && r==sheet.Height-1 && e.KeyModifiers==KeyModifiers.None)
                    {
                        e.Handled=true; AfterTable(index); return;
                    }
                    if (e.KeyModifiers==KeyModifiers.None)
                    {
                        if (e.Key==Key.Up && r>0) { e.Handled=true; cells[r-1,c].Focus(); return; }
                        if (e.Key==Key.Down && r+1<sheet.Height) { e.Handled=true; cells[r+1,c].Focus(); return; }
                        if (e.Key==Key.Left && c>0 && (cell.CaretIndex==0 || cell.SelectionStart==0 && cell.SelectionEnd==(cell.Text?.Length??0)))
                        { e.Handled=true; cells[r,c-1].Focus(); return; }
                        if (e.Key==Key.Right && c+1<sheet.Width && (cell.CaretIndex==(cell.Text?.Length??0) || cell.SelectionStart==0 && cell.SelectionEnd==(cell.Text?.Length??0)))
                        { e.Handled=true; cells[r,c+1].Focus(); return; }
                    }
                    if (e.Key==Key.Tab && e.KeyModifiers==KeyModifiers.Shift)
                    {
                        e.Handled=true;
                        if (c>0) cells[r,c-1].Focus();
                        else if (r>0) cells[r-1,sheet.Width-1].Focus();
                        return;
                    }
                    if(e.Key!=Key.Enter) return;
                    e.Handled=true;
                    if (e.KeyModifiers==KeyModifiers.Shift) cells[Math.Max(0,r-1),c].Focus();
                    else if (r+1<sheet.Height) cells[r+1,c].Focus();
                    else AfterTable(index);
                },Avalonia.Interactivity.RoutingStrategies.Tunnel);
            }
        }
        fields[index]=cells[0,0];
        var addRow=ActionButton(t["row"],()=>Store(sheet.Expand(true),true),"plus");
        var addCol=ActionButton(t["column"],()=>Store(sheet.Expand(false),true),"plus");
        addRow.IsEnabled=sheet.Height<Sheet.MaxRows;
        addCol.IsEnabled=sheet.Width<Sheet.MaxColumns;
        var reference=ActionButton(t["reference"],()=>
        {
            if (!Flush()) return;
            var sources=work!.Sheets();
            var choices=Choices(sources.Select((x,i)=>DisplayName(x.Title)+" · "+t["sheet"]+" "+(i+1)),
                Math.Max(0,sources.FindIndex(x=>x.Id!=block.Id)));
            var address=new TextBox { Text="A1" };
            Form(t["reference"],new StackPanel { Children={ Input("sheet",choices),Input("address",address) } },()=>
            {
                var a=address.Text?.Trim().ToUpperInvariant()??"";
                if (choices.SelectedIndex<0 || a.Length<2 || !char.IsAsciiLetter(a[0]) || !int.TryParse(a[1..],out var n)) return false;
                var source=sources[choices.SelectedIndex].Id;
                var data=work.LoadSheet(source);
                if (data==null || n<1 || n>data.Height || a[0]-'A'>=data.Width) return false;
                var formula=source==block.Id ? "="+a : $"=[{source}]!{a}";
                sheet[row,col]=formula;
                Store(sheet,false);
                statusLine.Text=Sheet.Address(row,col)+"     ƒx    "+formula;
                return true;
            });
        },"linked",true);
        var actions=Row(addRow,addCol,reference);
        actions.IsVisible=false;
        var header=GridOf("*,Auto","Auto",(Label(t["sheet"],13,Accent,true),0,0),(actions,1,0));
        var scroller=new ScrollViewer { MaxHeight=350,Content=grid,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
        var card=new Border { BorderThickness=new Thickness(1),BorderBrush=Rule,CornerRadius=new CornerRadius(6),Padding=new Thickness(8),
            Child=new StackPanel { Spacing=6,Children={header,statusLine,scroller} } };
        card.PropertyChanged+=(_,e)=>{
            if(e.Property==IsKeyboardFocusWithinProperty || e.Property==IsPointerOverProperty)
                actions.IsVisible=!locked && (card.IsKeyboardFocusWithin || card.IsPointerOver);
        };
        header.MinHeight=Design.ActionHeight;
        return card;
    }
}
