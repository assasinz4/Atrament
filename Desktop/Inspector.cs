namespace Atrament;

internal sealed partial class Shell
{
    private ContentControl inspector=new();
    private bool inspectorOpen;
    private int inspectorTab;
    private long? asOf;
    private void DrawInspector()
    {
        referenceArea.IsVisible=false;
        referenceArea.Content=null;
        inspector.IsVisible=(compactWorkspace?inspectorOverlay:inspectorOpen) && page!=null;
        if (page==null || work==null) { inspector.Content=null; return; }
        var data=page.Info;
        var index=Enabled(Modules.Atlas) || Enabled(Modules.Chronology) || data.Facts.Any(f=>f.Type==FieldType.Pages) ? work.Index() : null;
        var projected=index?.Project(asOf,null);
        if(!collapsed && !focusMode)DrawReferences(page,index,projected);
        if(!inspectorOpen && !inspectorOverlay){inspector.Content=null;return;}
        var panel=new StackPanel { Margin=new Thickness(14,14),Spacing=7 };
        var readOnly=page.ReadOnly;
        void Section(string key)
        {
            var caption=Label(t[key].ToUpper(),11,Muted,true);
            caption.LetterSpacing=1;
            caption.Margin=new Thickness(4,12,0,2);
            panel.Children.Add(caption);
        }
        void Note(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var note=Label(text,13,Muted);
            note.TextWrapping=TextWrapping.Wrap;
            note.Margin=new Thickness(5,0);
            panel.Children.Add(note);
        }
        panel.Children.Add(Label(t["inspector"],17,Ink,true));
        var tabRow=Row();tabRow.Spacing=4;
        foreach(var (idx,label) in new[]{(0,L("Özellikler","Details")),(1,L("Bağlantılar","Links")),(2,L("Anahat","Outline"))})
        {
            var tb=ActionButton(label,()=>{inspectorTab=idx;DrawInspector();});
            tb.FontSize=12;tb.MinHeight=26;tb.Padding=new Thickness(8,3);
            if(inspectorTab==idx)tb.Background=Tint;
            tabRow.Children.Add(tb);
        }
        panel.Children.Add(tabRow);
        if(inspectorTab==1)
        {
            var refs=work.TextReferences(page.Id);
            var edges=work.Connections(page.Id,asOf);
            panel.Children.Add(Label($"{L("Bağlantılar","Links")}  ·  {refs.Count+edges.Count}",12,Muted));
            foreach(var r in refs)
            {
                var btn=ActionButton((r.Incoming?"← ":"→ ")+DisplayName(r.Title),()=>Jump(new(r.Other,r.Block,r.Locator),r.Offset),"linked");
                btn.HorizontalAlignment=HorizontalAlignment.Stretch;btn.HorizontalContentAlignment=HorizontalAlignment.Left;
                panel.Children.Add(btn);
                if(r.Context.Length>0) Note(r.Context);
            }
            foreach(var edge in edges)
            {
                var btn=ActionButton($"{(edge.Incoming?"← ":"→ ")}{edge.Label} · {DisplayName(edge.Title)}",()=>OpenTab(edge.Other));
                btn.HorizontalAlignment=HorizontalAlignment.Stretch;btn.HorizontalContentAlignment=HorizontalAlignment.Left;
                panel.Children.Add(btn);
                var owner=edge.Owned?page.Info:work.Load(edge.Other).Info;
                if(owner.Facts.FirstOrDefault(f=>f.Id==edge.Id) is {} relation)
                {
                    Note(string.Join(" · ",new[]{relation.Value,relation.Source,relation.Perspective,relation.Canon,Period(relation.Since,relation.Until)}.Where(x=>!string.IsNullOrWhiteSpace(x))));
                    if(edge.Owned && !readOnly)panel.Children.Add(ActionButton(t["edit"],()=>EditFact(true,relation)));
                }
            }
            if(!readOnly) panel.Children.Add(ActionButton(t["newLink"],()=>EditFact(true),"plus"));
            inspector.Content=new Border { Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1,0,0,0),
                Child=new ScrollViewer { Content=panel } };
            return;
        }
        if(inspectorTab==2)
        {
            if(page.Blocks.Any(b=>b.Kind==BlockTypes.Heading)) { Section("outline07");panel.Children.Add(Outline()); }
            else Note(t["emptyList"]);
            inspector.Content=new Border { Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1,0,0,0),
                Child=new ScrollViewer { Content=panel } };
            return;
        }
        if (Enabled(Modules.Atlas) && index!=null && !readOnly)
        {
            if (data.World is { } meta)
            {
                Note(t["role"+meta.Role]);
                if (meta.Date!=null) Note(index.Resolve(page.Id)?.Caption??t["unknown"]);
                if (meta.Role==Role.Character && asOf is long year) Note(t["age"]+" · "+(index.Age(page.Id,year)??t["unknown"]));
            }
            panel.Children.Add(ActionButton(t["worldEdit"],()=>EditWorld(null),"entities"));
        }
        if (Enabled(Modules.Entities) || Enabled(Modules.Chronology) || data.Kind.Length>0 || setup.Profile==Profile.Personal)
        {
            if (Enabled(Modules.Entities) || data.Kind.Length>0 || setup.Profile==Profile.Personal)
            {
                panel.Children.Add(Label(data.Kind.Length==0 ? t["ordinary"] : data.Kind,15,Accent,true));
                Note(data.Aliases);
                Note(data.Categories);
            }
            if (Enabled(Modules.Chronology)) Note(data.Canon);
            if (!readOnly) panel.Children.Add(ActionButton(t["editDetails"],EditDetails,"settings"));
        }
        if (Enabled(Modules.Chronology))
        {
            var year=new TextBox { Text=asOf?.ToString(),PlaceholderText=t["asof"] };
            void Apply()
            {
                if (!Flush()) return;
                asOf=Year(year);
                DrawInspector();
            }
            year.KeyDown+=(_,e)=>{ if (e.Key==Avalonia.Input.Key.Enter) Guard(Apply); };
            panel.Children.Add(GridOf("*,Auto","Auto",(year,0,0),(ActionButton(t["apply"],Apply),1,0)));
        }
        if (Enabled(Modules.Entities) || data.Facts.Any(x=>x.Target==null) || setup.Profile==Profile.Personal)
        {
            Section("properties");
            var groups=data.Facts.Where(f=>f.Target==null).GroupBy(x=>x.Name);
            foreach (var group in groups)
            {
                var active=group.Where(x=>index?.Active(x,asOf)??x.ValidAt(asOf)).ToList();
                if (active.Count==0) Note(group.Key+" · "+t["unknown"]);
                foreach (var fact in active)
                {
                    var details=string.Join("  ·  ",new[]{fact.Canon,fact.Perspective,fact.Source}.Where(s=>s.Length>0));
                    var item=new StackPanel { Spacing=3 };
                    item.Children.Add(Label(fact.Name+Period(fact.Since,fact.Until),12,Muted));
                    var value=projected!=null && projected.Entries.TryGetValue(page.Id,out var entry)
                        ? projected.DisplayValue(entry,fact,asOf,t["unknown"]):fact.Binding?.Unset==true?t["unknown"]:fact.Value;
                    var text=Label(value,14,Ink,true);
                    text.TextWrapping=TextWrapping.Wrap;
                    item.Children.Add(text);
                    if (details.Length>0) item.Children.Add(Label(details,12,Accent));
                    var edit=ActionButton(t["edit"],()=>EditFact(false,fact));
                    edit.Content=item;
                    edit.HorizontalAlignment=HorizontalAlignment.Stretch;
                    edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    edit.Background=Paper;
                    edit.IsEnabled=!readOnly;
                    ToolTip.SetTip(edit,details+" "+t["edit"]);
                    panel.Children.Add(edit);
                    if(fact.Type==FieldType.Pages)
                        foreach(var id in fact.Binding?.Pages??[])
                            if(projected?.Entries.GetValueOrDefault(id) is {} target)
                                panel.Children.Add(ActionButton(DisplayName(target.Title),()=>OpenTab(id),"linked"));
                }
            }
            if (!readOnly && data.Kind.Length>0)
            {
                var missingSchema=work.SchemaFieldsFor(data.Kind)
                    .Where(sf=>!data.Facts.Any(f=>f.Name.Equals(sf.Name,StringComparison.OrdinalIgnoreCase))).ToList();
                foreach(var sf in missingSchema)
                {
                    if(sf.Options.Length>0)
                    {
                        var pick=Choices(sf.Options.Prepend(sf.Name+"…"));
                        pick.SelectionChanged+=(_,_)=>{
                            if(pick.SelectedIndex<=0)return;
                            var val=sf.Options[pick.SelectedIndex-1];
                            SaveInfo(page.Info with { Facts=[..page.Info.Facts,new Fact(Guid.NewGuid(),sf.Name,val,FieldType.Text)] });
                        };
                        panel.Children.Add(pick);
                    }
                    else
                    {
                        panel.Children.Add(ActionButton("+ "+sf.Name,()=>EditFact(false,new Fact(Guid.NewGuid(),sf.Name,"",FieldType.Text)),"plus"));
                    }
                }
            }
            if (!readOnly) panel.Children.Add(ActionButton(t["property"],()=>EditFact(false),"plus"));
        }
        var versions=Enabled(Modules.Chronology) && !readOnly ? work.Versions(page.Id) : [];
        if (versions.Count>0 && Enabled(Modules.Chronology) && !readOnly)
        {
            Section("changes");
            var previous=Choices(versions.Select(v=>$"{v.Recorded.ToLocalTime():g} · {v.Snapshot.Canon} · #{v.Revision}"));
            panel.Children.Add(previous);
            var restore=ActionButton(t["restore"],()=>
            {
                if (Flush()) SaveInfo(versions[previous.SelectedIndex].Snapshot);
            });
            panel.Children.Add(restore);
        }
        inspector.Content=new Border { Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1,0,0,0),
            Child=new ScrollViewer { Content=panel } };
    }

    private ScrollViewer referenceArea=new();
    private void DrawReferences(Page page,WorldIndex? index,WorldIndex? projected)
    {
        var panel=new StackPanel {Spacing=2,Margin=new Thickness(0,3,5,4)};
        var data=page.Info;
        var readOnly=page.ReadOnly;
        var references=work!.TextReferences(page.Id);
        var multi=(projected??work.Index().Project(asOf,null)).Entries.Values
            .SelectMany(e=>e.Info.Facts.Where(f=>f.Type==FieldType.Pages && f.Binding?.Pages?.Contains(page.Id)==true)
                .Select(f=>(Entry:e,Fact:f))).ToArray();
        if (Enabled(Modules.Links) || references.Count>0 || multi.Length>0)
        {
            var edges=work.Connections(page.Id,asOf);
            if (index!=null && asOf!=null)
                edges.RemoveAll(edge=>index.Entries.TryGetValue(edge.Owned ? page.Id : edge.Other,out var owner) &&
                    owner.Info.Facts.FirstOrDefault(x=>x.Id==edge.Id) is Fact f && !index.Active(f,asOf));
            foreach (var incoming in new[]{false,true})
            {
                var rows=edges.Where(x=>x.Incoming==incoming).ToList();
                var inline=references.Where(r=>r.Incoming==incoming).ToList();
                if(rows.Count==0 && inline.Count==0 && (!incoming || multi.Length==0))continue;
                var caption=Label(t[incoming?"backlinks":"outgoing"].ToUpper(),11,Muted,true);
                caption.Margin=new Thickness(6,7,0,1);
                panel.Children.Add(caption);
                if(incoming)foreach(var (owner,fact) in multi)
                    panel.Children.Add(ActionButton(DisplayName(owner.Title)+" · "+fact.Name,()=>OpenTab(owner.Id),"linked"));
                foreach(var r in inline)
                {
                    var title=DisplayName(r.Title)+(r.Trashed?" · "+t["trash"]:"");
                    var open=ActionButton(title,()=>Jump(new(r.Other,r.Block,r.Locator),r.Offset),"linked");
                    if(r.Label!=r.Title && open.Content is StackPanel row)
                    {
                        var text=Label(title+"  ·  "+r.Label.ReplaceLineEndings(" "),13,Ink);
                        text.MaxWidth=Math.Max(110,sidebarWidth-105);
                        row.Children[1]=text;
                    }
                    open.ContextMenu=PageMenu(r.Other,true);
                    open.HorizontalAlignment=HorizontalAlignment.Stretch;
                    open.HorizontalContentAlignment=HorizontalAlignment.Left;
                    ToolTip.SetTip(open,r.Label);
                    panel.Children.Add(open);
                    if(incoming)
                    {
                        var snippet=Label(r.Context,12,Muted);
                        snippet.TextWrapping=TextWrapping.Wrap;
                        snippet.MaxLines=3;
                        snippet.Margin=new Thickness(9,0,4,4);
                        ToolTip.SetTip(snippet,r.Context);
                        panel.Children.Add(snippet);
                    }
                }
                foreach (var edge in rows)
                {
                    var label=(edge.Direction==Direction.Undirected ? "— " : "")+edge.Label+Period(edge.Since,edge.Until);
                    var name=DisplayName(projected?.Entries.GetValueOrDefault(edge.Other)?.Title??edge.Title)+(edge.Trashed ? " · "+t["trash"] : "");
                    var open=ActionButton(name,()=>OpenTab(edge.Other));
                    open.Content=new StackPanel { Children={Label(label,12,Muted),Label(name,14,Accent,true)} };
                    var preview=work.Preview(edge.Other);
                    ToolTip.SetTip(open,label+" · "+name+(preview.Length==0 ? "" : "\n"+preview));
                    open.HorizontalAlignment=HorizontalAlignment.Stretch;
                    open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    var edit=ActionButton(t["edit"],()=>EditFact(true,data.Facts.Single(f=>f.Id==edge.Id)),"more",true);
                    edit.IsVisible=edge.Owned && !readOnly;
                    panel.Children.Add(GridOf("*,Auto","Auto",(open,0,0),(edit,1,0)));
                }
            }
            if (!readOnly) panel.Children.Add(ActionButton(t["newLink"],()=>EditFact(true),"plus"));
            var list=new StackPanel { Spacing=4,IsVisible=false };
            if (edges.Any(e=>e.Incoming)) panel.Children.Add(ActionButton(t["impact"],()=>
            {
                list.IsVisible=!list.IsVisible;
                if (!list.IsVisible || list.Children.Count>0) return;
                list.Children.Add(Label(t["impactHint"],12,Muted));
                foreach (var edge in work.Impact(page.Id,asOf).Values)
                    list.Children.Add(ActionButton(DisplayName(edge.Title),()=>OpenTab(edge.Other)));
            }));
            panel.Children.Add(list);
        }
        referenceArea.Content=panel;
        referenceArea.IsVisible=panel.Children.Count>0;
    }

    private static string Period(long? start,long? end)=>start==null && end==null ? "" :
        "  ·  "+(start?.ToString()??"…")+" – "+(end?.ToString()??"…");
}
