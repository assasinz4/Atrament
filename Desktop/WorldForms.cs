using System.Globalization;

namespace Atrament;

internal sealed partial class Shell
{
    private sealed record Options(Control Control,Func<Binding?> Read);
    private static int Int(TextBox box,int fallback=0)=>string.IsNullOrWhiteSpace(box.Text) ? fallback : int.Parse(box.Text,CultureInfo.InvariantCulture);
    private static TextBox Box(object? value=null)=>new() {Text=value?.ToString()??""};
    private static Grid Pair(Control a,Control b)=>GridOf("*,10,*","Auto",(a,0,0),(b,2,0));

    private (ComboBox Box,Func<Guid?> Selected) PageChoice(IEnumerable<Entry> entries,Guid? initial)
    {
        var list=entries.OrderBy(x=>x.Title).ToList();
        if (initial is Guid id && list.All(x=>x.Id!=id)) list.Add(new(id,t["missing"],Details.Empty,null));
        var box=Choices(list.Select(x=>DisplayName(x.Title)+" · "+x.Id.ToString()[..6]).Prepend("—"),
            list.FindIndex(x=>x.Id==initial)+1);
        return (box,()=>box.SelectedIndex<=0 ? null : list[box.SelectedIndex-1].Id);
    }

    private Options BindingFields(Binding? original,bool link)
    {
        var items=work!.Index().Entries.Values.ToList();
        var from=PageChoice(items,original?.From);
        var to=PageChoice(items,original?.To);
        var computed=PageChoice(items,original?.ComputedFrom);
        var age=new CheckBox {Content=t["age"],IsChecked=original?.Age??false};
        var usage=Box(original?.Usage);
        var reveal=Box(original?.Reveal);
        var panel=new StackPanel { Spacing=8,Children={Input("fromEvent",from.Box),Input("toEvent",to.Box)} };
        if (!link)
        {
            panel.Children.Add(Input("derive",computed.Box));
            panel.Children.Add(age);
        }
        var direction=Choices(t["directions"].Split('|'),(int)(original?.Direction??Direction.Forward));
        var attributes=Box(original?.Attributes);
        var historical=new CheckBox { Content=t["historicalName"],IsChecked=original?.HistoricalName==true };
        var operation=Choices(new[]{"—","SUM","COUNT","AVERAGE","MIN","MAX"},Math.Max(0,Array.IndexOf(new[]{"","SUM","COUNT","AVERAGE","MIN","MAX"},original?.Aggregate)));
        var measure=Box(original?.Measure);
        var via=Box(original?.Via);
        if (link)
        {
            panel.Children.Add(Input("direction",direction));
            panel.Children.Add(Input("usage",usage));
            panel.Children.Add(Input("attributes",attributes));
        }
        else
        {
            panel.Children.Add(historical);
            panel.Children.Add(Input("aggregate",operation));
            panel.Children.Add(Input("measure",measure));
            panel.Children.Add(Input("via",via));
        }
        panel.Children.Add(Input("reveal",reveal));
        return new(new Expander { Header=t["dependencies"],Content=panel,HorizontalAlignment=HorizontalAlignment.Stretch },()=>
        {
            var b=new Binding(from.Selected(),to.Selected(),computed.Selected(),age.IsChecked==true,original?.Geometry,
                usage.Text??"",string.IsNullOrWhiteSpace(reveal.Text) ? null : Int(reveal),(Direction)direction.SelectedIndex,attributes.Text??"",historical.IsChecked==true,
                operation.SelectedIndex>0 ? operation.SelectedItem?.ToString()??"" : "",measure.Text??"",via.Text??"");
            return b==new Binding() ? null : b;
        });
    }

    private void EditWorld(Guid? scenario)
    {
        if (!Flush() || page is not {ReadOnly:false}) return;
        var index=work!.Index(scenario);
        var item=index.Entries[page.Id];
        var m=item.Meta;
        var roles=Enum.GetValues<Role>();
        var role=Choices(roles.Select(r=>t["role"+r]),(int)m.Role);
        var ruleHint=Label(t["ruleHint"],13,Muted);
        ruleHint.TextWrapping=TextWrapping.Wrap;
        var kind=Box(item.Info.Kind);
        var canon=Box(item.Info.Canon);
        var year=Box(m.Date?.Year);
        var ordinal=Box(m.Date?.Ordinal);
        var approximate=new CheckBox { Content=t["approx"],IsChecked=m.Date?.Approximate==true };
        var duration=Box(m.Date?.Duration);
        var interval=Box(m.Date?.RepeatYears);
        var repetitions=Box(m.Date?.RepeatCount);
        var offset=Box(m.Date?.Offset);
        var dayOffset=Box(m.Date?.DayOffset);
        var anchor=PageChoice(index.Entries.Values.Where(x=>x.Id!=item.Id),m.Date?.Anchor);
        var calendar=PageChoice(index.Entries.Values.Where(x=>x.Meta.Role==Role.Calendar),m.Date?.Calendar);
        var months=Box(m.Months);
        var era=Box(m.Era);
        var epoch=Box(m.Epoch);
        var order=Box(m.Order);
        var goal=Box(m.Goal);
        var reveal=Box(m.Reveal);
        var complete=new CheckBox { Content=t["complete"],IsChecked=m.Complete };
        var publish=new CheckBox { Content=t["publishable"],IsChecked=m.Publish };
        var exceptions=Box(m.Exception);
        var impact=index.Affected(item.Id);
        var stack=new StackPanel { Children={
            Input("role",role),Suggested("kind",kind,work.EntityTypes().Concat(t["kinds"].Split('|'))),
            Suggested("canon",canon,t["statuses"].Split('|')),
            Pair(Input("eventYear",year),Input("ordinal",ordinal)),
            Input("calendar",calendar.Box), approximate, Input("duration",duration),
            Pair(Input("interval",interval),Input("repetitions",repetitions)),
            Input("relative",anchor.Box),Pair(Input("offset",offset),Input("dayoffset",dayOffset)),
            Pair(Input("order",order),Input("goal",goal)),complete,Input("reveal",reveal),publish,
            Input("exceptions",exceptions) } };
        var calendarPanel=new StackPanel { Spacing=8,Children={Input("months",months),Pair(Input("era",era),Input("epoch",epoch))} };
        stack.Children.Insert(1,calendarPanel);
        stack.Children.Insert(1,ruleHint);
        void RoleChanged()
        {
            calendarPanel.IsVisible=role.SelectedIndex==(int)Role.Calendar;
            ruleHint.IsVisible=role.SelectedIndex==(int)Role.Rule;
        }
        role.SelectionChanged+=(_,_)=>RoleChanged();
        RoleChanged();
        var affected=Label(t["impact"]+" · "+impact.Count,13,Accent);
        stack.Children.Insert(0,affected);
        foreach (var id in impact.Keys.Take(12)) stack.Children.Insert(1,Label("↳  "+index.Entries[id].Title,12,Muted));
        Form(t["worldEdit"],stack,()=>
        {
            var basis=anchor.Selected();
            var y=Year(year);
            var date=y==null && basis==null ? null : new DateSpec(basis==null ? y : null,basis,basis==null ? 0 : Year(offset)??0,
                approximate.IsChecked==true,Year(duration)??0,basis==null ? calendar.Selected() : null,
                basis==null ? Int(ordinal,1) : 1,basis==null ? 0 : Year(dayOffset)??0,Int(interval),Int(repetitions,1));
            var meta=new WorldData(roles[role.SelectedIndex],date,Int(order),Int(goal),
                string.IsNullOrWhiteSpace(reveal.Text) ? null : Int(reveal),complete.IsChecked==true,
                months.Text??"",era.Text??"",Year(epoch)??0,exceptions.Text??"",publish.IsChecked==true);
            meta.Validate();
            var proposed=item.Info with {Kind=kind.Text?.Trim()??"",Canon=canon.Text?.Trim()??"",World=meta};
            var preview=new WorldIndex(index.Entries.Values.Select(e=>e.Id==item.Id ? e with {Info=proposed} : e));
            preview.Resolve(item.Id);
            if (preview.Problems.TryGetValue(item.Id,out var issue)) throw new InvalidDataException(t[issue]);
            if (scenario is Guid id) work.Propose(id,item.Id,proposed);
            else { SaveInfo(proposed); Draw(); }
            return true;
        });
    }

    private void Capture()
    {
        if (!Flush()) return;
        var input=new TextBox {AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=240};
        input.AttachedToVisualTree+=(_,_)=>Dispatcher.UIThread.Post(()=>input.Focus());
        Form(t["capture"],new StackPanel {Children={input}},()=>
        {
            if (string.IsNullOrWhiteSpace(input.Text)) return false;
            var note=Page.New() with { Title=DateTime.Now.ToString("g"),Blocks=[Block.New().Edit(input.Text)],
                Data=Details.Empty with {World=new(Role.Inbox)} };
            page=work!.Save(note);
            view=View.Pages;
            Draw();
            return true;
        });
    }

    private void FromTemplate()
    {
        if(!Flush())return;
        var entries=work!.Index().Entries.Values.OrderByDescending(x=>x.Meta.Role==Role.Template).ThenBy(x=>x.Title).ToList();
        var pick=Choices(entries.Select(e=>DisplayName(e.Title)+" · "+e.Info.Kind));
        var title=Box();
        var references=new CheckBox {Content=t["keepRefs"]};
        var values=new StackPanel();
        var checkedFacts=new Dictionary<Guid,CheckBox>();
        void Refresh()
        {
            values.Children.Clear();checkedFacts.Clear();
            if(pick.SelectedIndex<0)return;
            foreach(var f in entries[pick.SelectedIndex].Info.Facts)
            {
                var reference=f.Target!=null || f.Type==FieldType.Pages || f.Binding?.ComputedFrom!=null;
                var check=new CheckBox {Content=f.Name+"  ·  "+(reference?t["references"]:f.Value),IsChecked=true,
                    IsEnabled=!reference || references.IsChecked==true,Tag=reference};
                checkedFacts.Add(f.Id,check);values.Children.Add(check);
            }
        }
        references.IsCheckedChanged+=(_,_)=>{foreach(var box in checkedFacts.Values.Where(b=>b.Tag is true))box.IsEnabled=references.IsChecked==true;};
        pick.SelectionChanged+=(_,_)=>Refresh();Refresh();
        Form(t["template"],new StackPanel {Children={Input("template",pick),Input("name",title),references,Input("keepValues",values)}},()=>
        {
            if (pick.SelectedIndex<0 || string.IsNullOrWhiteSpace(title.Text)) return false;
            page=work.Instantiate(entries[pick.SelectedIndex].Id,title.Text.Trim(),checkedFacts.Where(p=>p.Value.IsChecked==true && p.Value.IsEnabled).Select(p=>p.Key).ToHashSet(),references.IsChecked==true);
            view=View.Pages;
            Draw();
            return true;
        });
    }
}
