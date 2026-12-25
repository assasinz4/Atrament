namespace Atrament;

internal sealed partial class Shell
{
    private void SaveAsTemplate()
    {
        if(!Flush() || page==null)return;
        var title=Box(DisplayName(page.Title)+" · "+t["template"]);
        Form(t["saveTemplate"],new StackPanel {Children={Input("name",title)}},()=>
        {
            work!.SaveTemplate(page.Id,title.Text??"");
            RefreshList();return true;
        });
    }

    private void Embed(TableQuery query)
    {
        if(page is not {ReadOnly:false} || !Flush())return;
        Insert(query.AsBlock(),page.Blocks.Count);
    }

    private readonly List<(StackPanel Panel,TableQuery Query)> tables=[];
    private Control ResultTable(Block block,TextBox field)
    {
        var query=TableQuery.Parse(block.Text);
        field.IsReadOnly=true;
        field.Text=string.Join("  ·  ",new[]{t["results"],query.Search,query.Field,query.Term,query.Year?.ToString()}.Where(s=>!string.IsNullOrEmpty(s)));
        field.FontSize=14;field.Foreground=Accent;
        var list=new StackPanel {Spacing=1};
        tables.Add((list,query));RenderResults(list,query);
        return new Border {BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(6),
            Child=new StackPanel {Children={field,new ScrollViewer {Content=list,MaxHeight=330}}}};
    }

    private void RenderResults(StackPanel panel,TableQuery query)
    {
        panel.Children.Clear();
        foreach(var (id,title,value) in query.Rows(work!,t["unknown"]))
        {
            var open=ActionButton(DisplayName(title),()=>OpenTab(id));open.HorizontalAlignment=HorizontalAlignment.Stretch;
            var content=Label(value.ReplaceLineEndings(" "),13,Muted);content.TextTrimming=TextTrimming.CharacterEllipsis;
            var row=GridOf("2*,3*","Auto",(open,0,0),(content,1,0));
            row.Background=panel.Children.Count%2==0?Side:Paper;
            panel.Children.Add(row);
        }
        if(panel.Children.Count==0)panel.Children.Add(Label(t["none"],13,Muted));
    }
}
