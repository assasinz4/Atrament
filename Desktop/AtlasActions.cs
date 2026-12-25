using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed partial class Shell
{
    private string CompareEntries(Entry before,Entry after)
    {
        var rows=new List<string>();
        void Diff(string key,object? a,object? b)
        {
            if (!Equals(a,b)) rows.Add(t[key]+"   "+(a??"—")+"  →  "+(b??"—"));
        }
        Diff("kind",before.Info.Kind,after.Info.Kind);
        Diff("canon",before.Info.Canon,after.Info.Canon);
        var left=before.Meta;
        var right=after.Meta;
        Diff("role",t["role"+left.Role],t["role"+right.Role]);
        Diff("eventYear",left.Date?.Year,right.Date?.Year);
        Diff("ordinal",left.Date?.Ordinal,right.Date?.Ordinal);
        Diff("approx",left.Date?.Approximate,right.Date?.Approximate);
        Diff("offset",left.Date?.Offset,right.Date?.Offset);
        Diff("dayoffset",left.Date?.DayOffset,right.Date?.DayOffset);
        Diff("duration",left.Date?.Duration,right.Date?.Duration);
        string? Title(Guid? id)=>id is Guid key ? work!.Load(key).Title : null;
        Diff("relative",Title(left.Date?.Anchor),Title(right.Date?.Anchor));
        Diff("calendar",Title(left.Date?.Calendar),Title(right.Date?.Calendar));
        Diff("era",left.Era,right.Era);
        Diff("epoch",left.Epoch,right.Epoch);
        Diff("months",left.Months,right.Months);
        Diff("exceptions",left.Exception,right.Exception);
        Diff("goal",left.Goal,right.Goal);
        Diff("order",left.Order,right.Order);
        Diff("reveal",left.Reveal,right.Reveal);
        Diff("publishable",left.Publish,right.Publish);
        Diff("complete",left.Complete,right.Complete);
        foreach (var f in after.Info.Facts.Except(before.Info.Facts)) rows.Add("+  "+f.Name+" · "+f.Value);
        foreach (var f in before.Info.Facts.Except(after.Info.Facts)) rows.Add("−  "+f.Name+" · "+f.Value);
        return string.Join("\n",rows);
    }

    private void ReloadWorld()
    {
        histories.Clear();
        ResetMap();
        tabs.Clear();
        page=page==null ? null : work!.Load(work.ResolveId(page.Id));
        view=View.Pages;
        Draw();
    }

    private void RandomPage()
    {
        var items=work!.List().Where(x=>x.Id!=page?.Id).ToArray();
        if (items.Length>0) OpenTab(items[Random.Shared.Next(items.Length)].Id);
    }

    private void BranchDialog()
    {
        var name=Box();
        Form(t["branchNew"],new StackPanel {Children={Input("name",name)}},()=>
        {
            work!.CreateScenario(name.Text??"");
            lastMode="branches";
            Dispatcher.UIThread.Post(AtlasMenuAction);
            return true;
        });
    }

    private void Generator()
    {
        if (page is not {ReadOnly:false}) return;
        var input=Box(string.Join("\n",page.Blocks.Where(b=>b.Kind==BlockTypes.Paragraph).Select(b=>b.Text)));
        input.AcceptsReturn=true;
        input.MinHeight=100;
        var seed=Box(Random.Shared.Next());
        var output=Box();
        var run=ActionButton(t["generate"],()=>output.Text=WorldIndex.Generate(input.Text??"",Int(seed)));
        Form(t["generate"],new StackPanel { Children={Input("tableHint",input),Input("seed",seed),run,Input("result",output)} },()=>
        {
            if (string.IsNullOrWhiteSpace(output.Text)) return false;
            Insert(Block.New() with {Text=output.Text},page.Blocks.Count);
            return true;
        });
    }

    private void MergeDialog(Guid source)
    {
        var other=work!.Load(source);
        var stack=new StackPanel();
        var summary=Label(t["mergeNote"],14,Muted);
        summary.TextWrapping=TextWrapping.Wrap;
        stack.Children.Add(summary);
        foreach(var doc in new[]{page!,other})
        {
            stack.Children.Add(Label(DisplayName(doc.Title)+" · "+doc.Info.Kind+" · "+doc.Info.Canon,15,Accent,true));
            stack.Children.Add(Label(doc.Blocks.Count+" "+t["blocks"]+" · "+work.Connections(doc.Id).Count+" "+t["Links"]));
            foreach(var f in doc.Info.Facts) stack.Children.Add(Label(f.Name+" · "+f.Value));
        }
        var agree=new CheckBox {Content=t["mergeConfirm"]};
        stack.Children.Add(agree);
        Form(t["merge"],stack,()=>
        {
            if (agree.IsChecked!=true) return false;
            var copy=work.FilePath+"."+Guid.NewGuid().ToString("N")[..8]+".atrament";
            work.Backup(copy);
            work.MergeEntries(page!.Id,source);
            ReloadWorld();
            status.Text=t["backed"];
            ToolTip.SetTip(status,copy);
            return true;
        });
    }

    private void PublishDialog()
    {
        var items=work!.Index().Entries.Values.Where(e=>e.Meta.Publish).ToArray();
        if (items.Length==0) {Error(t["publishHint"]);return;}
        var choices=items.ToDictionary(e=>e.Id,e=>new CheckBox {Content=DisplayName(e.Title)+" · "+e.Info.Canon+" · "+(e.Meta.Reveal??0)});
        var milestone=Box(0);
        var note=Label(t["publishNote"],13,Muted);
        note.TextWrapping=TextWrapping.Wrap;
        var panel=new StackPanel { Children={note,Input("milestone",milestone)} };
        foreach(var check in choices.Values) panel.Children.Add(check);
        var preview=new TextBox {IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=150};
        string Render()=>work.Wiki(choices.Where(x=>x.Value.IsChecked==true).Select(x=>x.Key).ToHashSet(),Int(milestone));
        panel.Children.Add(ActionButton(t["preview"],()=>preview.Text=Render()));
        panel.Children.Add(preview);
        Form(t["wiki"],panel,()=>
        {
            var html=Render();
            if (html!=preview.Text) { preview.Text=html; throw new InvalidOperationException(t["checkPreview"]); }
            Dispatcher.UIThread.Post(()=>SaveWiki(html));
            return true;
        });
    }

    private async void SaveWiki(string html)
    {
        try
        {
            var dest=await StorageProvider.SaveFilePickerAsync(new()
            {Title=t["wiki"],SuggestedFileName="index.html",DefaultExtension="html"});
            if(dest?.TryGetLocalPath() is not string path) return;
            await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            await output.WriteAsync(System.Text.Encoding.UTF8.GetBytes(html));
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
