namespace Atrament;

internal sealed partial class Shell
{
    private Control QueryView(WorldIndex index,List<Entry> entries,Action<Guid> go,long? year,string search,string? perspective,Guid? branch,Action<TableQuery> embed)
    {
        var keys=entries.SelectMany(e=>e.Info.Facts.Select(f=>f.Name)).Distinct().Order().ToArray();
        var property=Choices(keys.Prepend(t["allFields"]));
        var compare=Choices(["=", "≠", ">", "≥", "<", "≤", "∋"]);
        var term=Box();
        term.PlaceholderText=t["value"];
        var operation=Choices(["COUNT","SUM","AVERAGE","MIN","MAX"]);
        var results=new StackPanel { Spacing=6 };
        TableQuery Filter()=>new(View.Pages,search,property.SelectedIndex<=0?null:property.SelectedItem as string,compare.SelectedIndex,
            term.Text??"",true,year,perspective,branch);
        void Update()
        {
            results.Children.Clear();
            var pages=new List<(Entry Page,string Text)>();
            var numbers=new List<decimal>();
            var key=property.SelectedIndex<=0 ? null : property.SelectedItem as string;
            var query=Filter();
            foreach (var e in entries)
            {
                var values=e.Info.Facts.Where(f=>key==null||f.Name==key)
                    .Select(f=>index.DisplayValue(e,f,year,t["unknown"])).Where(query.Accept).ToList();
                if(values.Count==0) continue;
                pages.Add((e,string.Join(" · ",values)));
                foreach(var value in values) if(decimal.TryParse(value,System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.CurrentCulture,out var n) ||
                    decimal.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)) numbers.Add(n);
            }
            string result;
            try
            {
                result=operation.SelectedIndex==0 ? pages.Count.ToString() : numbers.Count==0 ? "—" : (operation.SelectedIndex switch
                    {1=>numbers.Sum(),2=>numbers.Average(),3=>numbers.Min(),_=>numbers.Max()}).ToString();
            }
            catch(OverflowException){ result="#NUM!"; }
            results.Children.Add(Label(operation.SelectedItem+"   "+result,19,Accent,true));
            foreach (var (e,value) in pages)
                results.Children.Add(ActionButton(DisplayName(e.Title)+"    ·    "+value,()=>go(e.Id)));
        }
        property.SelectionChanged+=(_,_)=>Update();
        compare.SelectionChanged+=(_,_)=>Update();
        term.TextChanged+=(_,_)=>Update();
        operation.SelectionChanged+=(_,_)=>Update();
        Update();
        var bar=GridOf("*,84,*,135","Auto",(property,0,0),(compare,1,0),(term,2,0),(operation,3,0));
        bar.ColumnSpacing=8;
        return new StackPanel {Spacing=14,Children={bar,ActionButton(t["embed"],()=>embed(Filter()),"sheet"),results}};
    }

    private Control ArcView(WorldIndex index,List<Entry> all,Action<Guid> go,long? year)
    {
        var panel=new StackPanel {Spacing=8};
        var rows=all.Where(e=>e.Meta.Role is Role.Plot or Role.Mystery or Role.Chapter or Role.Scene)
            .SelectMany(e=>index.Occurrences(e.Id,year).Select(d=>(e,d))).OrderBy(x=>x.e.Meta.Order).ToList();
        if (rows.Count==0) return Label(t["arcHint"],13,Muted);
        var first=rows.Min(x=>x.d.Year);
        var last=rows.Max(x=>x.d.LastYear);
        var span=(double)(last-first+1);
        panel.Children.Add(Label(first+"    →    "+last,14,Accent,true));
        foreach(var (e,date) in rows)
        {
            var strip=new Canvas {Background=Side,Height=32,Width=440};
            var bar=new Border {Height=14,CornerRadius=new CornerRadius(4),Background=e.Meta.Complete?Muted:Accent,
                Width=Math.Max(4,432*(double)(date.LastYear-date.Year+1)/span)};
            ToolTip.SetTip(bar,date.Caption);
            Put(strip,bar,432*(double)(date.Year-first)/span,9);
            panel.Children.Add(GridOf("*,440","Auto",(ActionButton(e.Meta.Order+"   "+DisplayName(e.Title)+"   ·   "+date.Caption,()=>go(e.Id)),0,0),(strip,1,0)));
        }
        return panel;
    }
}
