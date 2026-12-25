using System.Globalization;

namespace Atrament;

internal sealed partial class Shell
{
    private Setup setup=new(Profile.Personal,Setup.Defaults(Profile.Personal));
    private bool Enabled(Modules module)=>setup.Enabled.HasFlag(module);
    private bool VisibleView(View v)=>v switch
    {
        View.Entities=>Enabled(Modules.Entities),
        View.Linked=>Enabled(Modules.Links),
        View.Tasks=>Enabled(Modules.Tasks),
        _=>true
    };

    private Control Input(string key,Control field)=>new StackPanel
    {
        Spacing=4, Children={Label(t[key],12,Muted,true),field}
    };

    private ComboBox Choices(IEnumerable<string> names,int index=0)
    {
        var box=new ComboBox { HorizontalAlignment=HorizontalAlignment.Stretch };
        foreach (var name in names) box.Items.Add(name);
        box.SelectedIndex=index;
        return box;
    }

    private Control Suggested(string key,TextBox input,IEnumerable<string> options)
    {
        var examples=ActionButton(t["defaults"],()=>{},"expanded",true);
        Menu(examples,options.Distinct().Select<string,(string,Action)>(s=>(s,()=>input.Text=s)).ToArray());
        return Input(key,GridOf("*,Auto","Auto",(input,0,0),(examples,1,0)));
    }

    private async void Form(string title,StackPanel contents,Func<bool> save,Action? remove=null)
    {
        try
        {
            var window=new Window { Title=title,Width=460,Height=580,MinHeight=310,MinWidth=340,
                RequestedThemeVariant=RequestedThemeVariant,Background=Paper,WindowStartupLocation=WindowStartupLocation.CenterOwner };
            var alert=Label("",13,Accent);
            alert.TextWrapping=TextWrapping.Wrap;
            void Commit(bool deleting)
            {
                try
                {
                    if (deleting) remove!();
                    else if (!save()) { alert.Text=t["badFact"]; return; }
                    window.Close();
                }
                catch(Exception ex) { alert.Text=ex.Message; }
            }
            var buttons=Row(ActionButton(t["cancel"],()=>window.Close()),ActionButton(t["save"],()=>Commit(false),primary:true));
            if (remove!=null) buttons.Children.Insert(0,ActionButton(t["removeFact"],()=>Commit(true)));
            buttons.HorizontalAlignment=HorizontalAlignment.Right;
            contents.Spacing=12;
            var layout=GridOf("*","*,Auto,58",(new ScrollViewer { Content=contents },0,0),(alert,0,1),(buttons,0,2));
            layout.Margin=new Thickness(20,20,20,4);
            window.Content=layout;
            await window.ShowDialog(this);
        }
        catch(Exception ex) { Error(ex.Message); }
    }

    private void ProfileDialog()
    {
        if (!Flush()) return;
        var profiles=Enum.GetValues<Profile>();
        var select=Choices(profiles.Select(p=>t[p.ToString()]),(int)setup.Profile);
        var stack=new StackPanel { Children={Input("profile",select),Label(t["modules"],15,Ink,true)} };
        var checks=new Dictionary<Modules,CheckBox>();
        foreach (var mod in Enum.GetValues<Modules>().Skip(1))
        {
            var check=new CheckBox { Content=t[mod.ToString()],IsChecked=Enabled(mod) };
            checks.Add(mod,check);
            stack.Children.Add(check);
        }
        select.SelectionChanged+=(_,_)=>
        {
            if (select.SelectedIndex<0) return;
            var defaults=Setup.Defaults(profiles[select.SelectedIndex]);
            foreach (var (mod,check) in checks) check.IsChecked=defaults.HasFlag(mod);
        };
        stack.Children.Add(Label("Local-first. AI-free. Yours.",12,Muted));
        Form(t["profile"],stack,()=>
        {
            var flags=checks.Where(x=>x.Value.IsChecked==true).Aggregate(Modules.None,(acc,x)=>acc|x.Key);
            work!.Settings=new(profiles[select.SelectedIndex],flags);
            setup=work.Settings;
            if (!VisibleView(view)) view=View.Pages;
            if (!Enabled(Modules.Chronology)) asOf=null;
            Draw();
            return true;
        });
    }

    private void SaveInfo(Details next)
    {
        var old=page!;
        if (next.Same(old.Info)) return;
        page=work!.Save(old with { Data=next });
        lastTree=null;
        foreach(var (panel,query) in tables)RenderResults(panel,query);
        CurrentHistory.Record(old);
        SetUndoState();
        RefreshList();
        DrawInspector();
        status.Text=t["saved"];
    }

    private void EditDetails()
    {
        if (!Flush()) return;
        var info=page!.Info;
        var kind=new TextBox { Name="EntityKind",Text=info.Kind };
        var aliases=new TextBox { Text=info.Aliases };
        var categories=new TextBox { Text=info.Categories };
        var canon=new TextBox { Text=info.Canon };
        var stack=new StackPanel();
        if (Enabled(Modules.Entities) || info.Kind.Length>0 || setup.Profile==Profile.Personal)
        {
            stack.Children.Add(Suggested("kind",kind,work!.EntityTypes().Concat(t["kinds"].Split('|'))));
            stack.Children.Add(Input("aliases",aliases));
            stack.Children.Add(Input("categories",categories));
        }
        if (Enabled(Modules.Chronology)) stack.Children.Add(Suggested("canon",canon,t["statuses"].Split('|')));
        Form(t["editDetails"],stack,()=>
        {
            SaveInfo(info with { Kind=kind.Text?.Trim()??"",Aliases=aliases.Text?.Trim()??"",Categories=categories.Text?.Trim()??"",Canon=canon.Text?.Trim()??"" });
            return true;
        });
    }

    private static long? Year(TextBox field)=>string.IsNullOrWhiteSpace(field.Text) ? null : long.Parse(field.Text,CultureInfo.InvariantCulture);

    private void EditFact(bool link,Fact? old=null,string? selected=null)
    {
        if (!Flush()) return;
        var info=page!.Info;
        var name=new TextBox { Name="FactName", Text=old?.Name ?? "" };
        var inverse=new TextBox { Text=old?.Inverse ?? "" };
        var value=new TextBox { Name="FactValue", Text=old?.Value ?? selected ?? "" };
        var types=Enum.GetValues<FieldType>().Where(x=>x!=FieldType.Reference).ToArray();
        var type=Choices(types.Select(x=>t[x.ToString()]),link ? 0 : Array.IndexOf(types,old?.Type??FieldType.Text));
        var targets=link ? work!.List().Where(x=>x.Id!=page.Id).ToList() : [];
        if (old?.Target is Guid id && targets.All(x=>x.Id!=id)) targets.Add(new(id,t["trash"],false));
        var target=Choices(targets.Select(x=>DisplayName(x.Title)+"  ·  "+x.Id.ToString()[..6]),targets.FindIndex(x=>x.Id==old?.Target));
        target.PlaceholderText=t["target"];
        var start=new TextBox { Text=old?.Since?.ToString() };
        var end=new TextBox { Text=old?.Until?.ToString() };
        var source=new TextBox { Text=old?.Source ?? "" };
        var who=new TextBox { Text=old?.Perspective ?? "" };
        var canon=new TextBox { Text=old?.Canon ?? "" };
        var stack=new StackPanel();
        var advanced=link || Enabled(Modules.Atlas) || Enabled(Modules.Entities);
        var binding=advanced ? BindingFields(old?.Binding,link) : null;
        if (link)
        {
            stack.Children.Add(Input("target",target));
            stack.Children.Add(Input("relation",name));
            stack.Children.Add(Input("inverse",inverse));
        }
        else
        {
            stack.Children.Add(Input("name",name));
            stack.Children.Add(Input("type",type));
        }
        var field=Input("value",value);
        stack.Children.Add(field);
        var options=new StackPanel();
        var refs=new Dictionary<Guid,CheckBox>();
        var list=new ScrollViewer {MaxHeight=175,Content=options};
        stack.Children.Add(list);
        void ShowType()
        {
            list.IsVisible=!link && type.SelectedIndex>=0 && types[type.SelectedIndex]==FieldType.Pages;
            field.IsVisible=!list.IsVisible;
            if(!list.IsVisible || refs.Count>0)return;
            foreach(var p in Sorted(work!.List()).Where(x=>x.Id!=page.Id))
            {
                var check=new CheckBox {Content=DisplayName(p.Title),IsChecked=old?.Binding?.Pages?.Contains(p.Id)==true};
                options.Children.Add(check);refs.Add(p.Id,check);
            }
        }
        type.SelectionChanged+=(_,_)=>ShowType();ShowType();
        stack.Children.Add(Input("citation",source));
        if (Enabled(Modules.Chronology))
        {
            stack.Children.Add(GridOf("*,10,*","Auto",(Input("since",start),0,0),(Input("until",end),2,0)));
            stack.Children.Add(Suggested("perspective",who,t["perspectives"].Split('|')));
            stack.Children.Add(Suggested("canon",canon,t["statuses"].Split('|')));
        }
        if (binding!=null) stack.Children.Add(binding.Control);
        Form(t[old!=null ? "edit" : link ? "newLink" : "property"],stack,()=>
        {
            if (link && target.SelectedIndex<0) return false;
            var kind=link ? FieldType.Reference : types[type.SelectedIndex];
            var content=value.Text?.Trim()??"";
            if (kind==FieldType.Decimal && prefs.Language=="tr") content=content.Replace(',','.');
            var extra=binding==null ? old?.Binding : binding.Read();
            if(extra!=null)extra=extra with {Unset=false,Pages=null};
            if(kind==FieldType.Pages)
            {
                var ids=refs.Where(p=>p.Value.IsChecked==true).Select(p=>p.Key).ToArray();
                if(ids.Length==0)return false;
                extra=(extra??new Binding()) with {Pages=ids,Aggregate="",ComputedFrom=null};
                content="";
            }
            if (extra?.Aggregate.Length>0 && (string.IsNullOrWhiteSpace(extra.Measure) || extra.ComputedFrom!=null)) return false;
            if (!link && (extra?.ComputedFrom!=null || extra?.Aggregate.Length>0)) {kind=FieldType.Text; content="ƒ"; }
            var fact=new Fact(old?.Id??Guid.NewGuid(),name.Text?.Trim()??"",content,kind,
                link ? targets[target.SelectedIndex].Id : null,inverse.Text??"",Year(start),Year(end),
                source.Text??"",who.Text??"",canon.Text??"",extra);
            if (!fact.Valid) return false;
            SaveInfo(info with { Facts=old==null ? [..info.Facts,fact] : info.Facts.Select(x=>x.Id==old.Id ? fact : x).ToArray() });
            return true;
        },old==null ? null : ()=>SaveInfo(info with { Facts=info.Facts.Where(x=>x.Id!=old.Id).ToArray() }));
    }
}
