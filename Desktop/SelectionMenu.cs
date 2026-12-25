using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Atrament;

internal sealed partial class Shell
{
    private void AttachContext(TextBox box,int index,int stamp)
    {
        var menu=new ContextMenu();
        box.ContextFlyout=null;
        box.ContextMenu=menu;
        int pointer=-1;
        TextLink? hovered=null;
        box.PointerMoved+=(_,e)=>
        {
            if(generation!=stamp || page==null || e.GetCurrentPoint(box).Properties.IsLeftButtonPressed)return;
            var links=page.Blocks[index].References;
            if(links.Count==0 && hovered==null)return;
            var presenter=box.GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
            if(presenter==null)return;
            var point=e.GetPosition(presenter);
            var hit=presenter.TextLayout.HitTestPoint(point);
            int at=hit.TextPosition-(hit.IsTrailing?1:0);
            var link=links.FirstOrDefault(l=>at>=l.Start && at<l.End &&
                presenter.TextLayout.HitTestTextRange(l.Start,l.Length).Any(r=>r.Contains(point)));
            if(link==hovered)return;
            hovered=link;ToolTip.SetTip(box,null);
            if(link==null)return;
            Guard(()=>{
                var target=work!.Load(link.Target);
                var part=target.Blocks.FirstOrDefault(b=>b.Id==link.Destination);
                var preview=part!=null && DocumentCommands.Convertible(part)?part.Text:work.Preview(target.Id);
                var tip=new StackPanel {Spacing=4,MaxWidth=300};
                tip.Children.Add(Label(DisplayName(target.Title),14,null,true));
                if(preview.Length>0)tip.Children.Add(new TextBlock {Text=preview[..Math.Min(preview.Length,180)],TextWrapping=TextWrapping.Wrap,MaxLines=4});
                tip.Children.Add(Label(HostShortcutLabel(L("Ctrl+tık ile aç","Ctrl+click to open")),12,Muted));
                ToolTip.SetTip(box,tip);
            });
        };
        box.AddHandler(PointerPressedEvent,(_,args)=>
        {
            if (generation!=stamp) return;
            var presenter=box.GetVisualDescendants().OfType<RichPresenter>().FirstOrDefault();
            if(presenter==null) return;
            var position=args.GetPosition(presenter);
            var hit=presenter.TextLayout.HitTestPoint(position);
            int at=hit.TextPosition;
            if(hit.IsTrailing && at>0) at--;
            var point=args.GetCurrentPoint(box);
            if(point.Properties.IsRightButtonPressed)
            {
                pointer=at;
                args.Handled=true;
                var start=Math.Min(box.SelectionStart,box.SelectionEnd);
                var end=Math.Max(box.SelectionStart,box.SelectionEnd);
                box.Focus();
                if (start==end || at<start || at>=end)
                    box.SelectionStart=box.SelectionEnd=box.CaretIndex=Math.Clamp(at,0,box.Text?.Length??0);
                else { box.SelectionStart=start;box.SelectionEnd=end; }
            }
            else if(point.Properties.IsLeftButtonPressed && args.KeyModifiers==PrimaryModifier &&
                page!.Blocks[index].References.FirstOrDefault(l=>at>=l.Start && at<l.End &&
                    presenter.TextLayout.HitTestTextRange(l.Start,l.Length).Any(r=>r.Contains(position))) is { } link)
            {
                args.Handled=true;
                Guard(()=>Jump(ToTarget(link)));
            }
        },RoutingStrategies.Tunnel);

        box.AddHandler(PointerReleasedEvent,(_,args)=>
        {
            if(args.InitialPressMouseButton!=MouseButton.Right || stamp!=generation) return;
            args.Handled=true;
            Guard(()=>{ Populate(); menu.Open(box); });
        },RoutingStrategies.Tunnel);
        box.AddHandler(KeyDownEvent,(_,args)=>
        {
            if(args.KeyModifiers==PrimaryModifier && args.Key is Key.C or Key.X or Key.V)
            {
                args.Handled=true;
                if(args.Key==Key.V) PasteSelection(box,index);else CopySelection(box,index,args.Key==Key.X);
                return;
            }
            if(args.Key!=Key.Apps && !(args.Key==Key.F10 && args.KeyModifiers==KeyModifiers.Shift)) return;
            args.Handled=true;
            Guard(()=>{ Populate(); menu.Open(box); });
        },RoutingStrategies.Tunnel);

        void Populate()
        {
            if(generation!=stamp || page==null || work==null) return;
            menu.Items.Clear();
            var block=page.Blocks[index];
            int start=Math.Min(box.SelectionStart,box.SelectionEnd);
            int end=Math.Max(box.SelectionStart,box.SelectionEnd);
            var at=pointer>=0 ? pointer : start;
            pointer=-1;
            var selected=block.Text[start..end];
            var existing=block.References.FirstOrDefault(l=>at>=l.Start && at<l.End);
            MenuItem Item(string title,Action run)
            {
                var item=new MenuItem {Header=title};
                item.Click+=(_,_)=>{if (generation==stamp) Guard(run);};
                return item;
            }

            if(!page.ReadOnly){
                menu.Items.Add(Item(L("İç bağlantı ekle","Insert internal link")+" · "+KeyFor("link"),()=>{activeBlock=index;AddNoteLink();}));
                menu.Items.Add(Item(L("Blokları seç","Select blocks"),()=>BlockSelection(index)));
                menu.Items.Add(Item(L("Paragraf ve dipnot","Paragraph and footnote"),()=>ParagraphDialog(index)));
            }
            menu.Items.Add(Item("Web Clipper",ClipPage));
            var marks=box.GetVisualDescendants().OfType<TextMarks>().FirstOrDefault();
            var error=marks?.Errors.FirstOrDefault(m=>at>=m.Start && at<m.End);
            if (!page.ReadOnly && error!=null && spelling!=null)
            {
                var suggestions=new MenuItem {Header=t["suggestions"],IsEnabled=false};
                menu.Items.Add(suggestions);
                AddCorrections(menu,suggestions,box,error,stamp);
                menu.Items.Add(Item(t["ignore"],()=>{spelling.Accept(error.Text,false);UpdateSpelling(true);}));
                menu.Items.Add(Item(t["dictionary"],()=>{spelling.Accept(error.Text,true);UpdateSpelling(true);}));
                menu.Items.Add(new Separator());
            }

            if(existing!=null)
            {
                menu.Items.Add(Item(t["openLinked"],()=>Jump(ToTarget(existing))));
                menu.Items.Add(Item(t["mini"],()=>OpenPanes([existing.Target],true,false,ToTarget(existing))));
                if(!page.ReadOnly)
                menu.Items.Add(Item(t["unlink"],()=>
                {
                    var blocks=page.Blocks.ToArray();
                    blocks[index]=blocks[index].Mark(existing.Start,existing.End,null);
                    Changed(page with { Blocks=blocks });
                    if (Flush()) ShowEditor(index,existing.End);
                }));
            }
            if(block.Urls?.FirstOrDefault(u=>u.Start<=at && at<u.End) is UrlSpan url)
                menu.Items.Add(Item(t["copyUrl"],()=>CopyAddress(url.Url)));
            if(page.ReadOnly)
            {
                menu.Items.Add(Item(t["copyTarget"],()=>TakeTarget(block)));
                menu.Items.Add(Item(t["copy"],()=>CopySelection(box,index,false)));
                menu.Items.Add(Item(t["selectText"],box.SelectAll));return;
            }
            if (!string.IsNullOrWhiteSpace(selected))
            {
                void Link(Guid? id,string? kind=null)
                {
                    if(generation!=stamp || !Flush()) return;
                    var before=page;
                    var result=work.LinkSelection(before,index,start,end,id,kind);
                    CurrentHistory.Record(before);
                    page=result.Source;
                    if(kind!=null) histories.Remove(result.Target.Id);
                    view=View.Pages;
                    folded.Clear();
                    Draw();
                    FocusField(index,end);
                }

                void Choose(List<PageInfo> targets,string? kind)
                {
                    var titles=targets.Select(x=>DisplayName(x.Title)).ToList();
                    if(kind!=null) titles.Add(t["newTarget"]);
                    var pick=Choices(titles,-1);
                    pick.PlaceholderText=t["chooseTarget"];
                    Form(t["linkExisting"],new StackPanel {Children={Input("target",pick)}},()=>
                    {
                        if(pick.SelectedIndex<0) throw new InvalidOperationException(t["chooseTarget"]);
                        Link(pick.SelectedIndex==targets.Count ? null : targets[pick.SelectedIndex].Id,kind);
                        return true;
                    });
                }

                void Assign(string kind)
                {
                    if(existing!=null && existing.Start==start && existing.End==end)
                    {
                        Link(existing.Target,kind);return;
                    }
                    var options=work.List().Where(x=>x.Id!=page.Id && x.Title.Trim().Equals(selected.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToList();
                    if(options.Count==0) Link(null,kind);
                    else if(options.Count==1 && work.Load(options[0].Id).Info.Kind is var prior && (prior.Length==0 || prior==kind))
                        Link(options[0].Id,kind);
                    else Choose(options,kind);
                }

                var targets=work.List().Where(x=>x.Id!=page.Id).OrderBy(x=>x.Title).ToList();
                var choose=Item(t["linkExisting"],()=>Choose(targets,null));
                choose.IsEnabled=targets.Count>0;
                menu.Items.Add(choose);
                menu.Items.Add(Item(t["linkNew"],()=>Link(null)));
                var types=new MenuItem {Header=t["assignType"]};
                foreach(var kind in work.EntityTypes().Concat(t["kinds"].Split('|')).Distinct())
                    types.Items.Add(Item(kind,()=>Assign(kind)));
                types.Items.Insert(0,Item(t["customType"],()=>
                {
                    var kind=Box();
                    Form(t["customType"],new StackPanel { Children={Input("type",kind)} },()=>
                    {
                        if(string.IsNullOrWhiteSpace(kind.Text)) return false;
                        var value=kind.Text.Trim();
                        Dispatcher.UIThread.Post(()=>Guard(()=>Assign(value)));
                        return true;
                    });
                }));
                menu.Items.Add(types);
                var properties=new MenuItem {Header=t["quickProperty"]};
                properties.Items.Add(Item(t["addSelected"],()=>EditFact(false,selected:selected)));
                foreach(var fact in page.Info.Facts.Where(f=>f.Type==FieldType.Text && f.Binding==null))
                    properties.Items.Add(Item(fact.Name+" · "+fact.Value,()=>
                    {
                        if (!Flush()) return;
                        SaveInfo(page.Info with {Facts=page.Info.Facts.Select(f=>f.Id==fact.Id ? f with {Value=selected} : f).ToArray()});
                    }));
                menu.Items.Add(properties);
            }
            menu.Items.Add(Item(t["extractPage"],()=>ExtractDialog(index,start<end?start:null,start<end?end:null)));
            menu.Items.Add(Item(t["copyTarget"],()=>TakeTarget(block)));
            if(pendingTarget!=null)
            {
                menu.Items.Add(Item(t["insertTarget"],()=>UseTarget(index,false,start,end)));
                menu.Items.Add(Item(t["insertLive"],()=>UseTarget(index,true)));
            }
            var convert=new MenuItem {Header=t["convertTo"]};
            foreach(var k in BlockTypes.All.Where(k=>k!=block.Kind && DocumentCommands.Convertible(Block.New(k))))
                convert.Items.Add(Item(t[k],()=>ConvertBlock(index,k)));
            menu.Items.Add(convert);
            if(menu.Items.Count>0) menu.Items.Add(new Separator());
            if(end>start)
            {
                menu.Items.Add(Item(t["cut"],()=>CopySelection(box,index,true)));
                menu.Items.Add(Item(t["copy"],()=>CopySelection(box,index,false)));
            }
            menu.Items.Add(Item(t["paste"],()=>PasteSelection(box,index)));
            menu.Items.Add(Item(t["selectText"],box.SelectAll));
            menu.Items.Add(Item(t["spelling"],SpellOptions));
        }
    }

    private async void AddCorrections(ContextMenu menu,MenuItem placeholder,TextBox box,WordRange error,int stamp)
    {
        try
        {
            var suggestions=await spelling!.Suggestions(error.Text);
            if (generation!=stamp || !menu.Items.Contains(placeholder)) return;
            if (suggestions.Length==0) {placeholder.Header=t["noSuggestions"];return;}
            menu.Items.Remove(placeholder);
            foreach(var word in suggestions.Reverse())
            {
                var item=new MenuItem { Header=word };
                item.Click+=(_,_)=>
                {
                    if (generation!=stamp || box.Text==null || box.Text.Length<error.End ||
                        box.Text[error.Start..error.End]!=error.Text) return;
                    box.Focus();
                    box.SelectionStart=error.Start;box.SelectionEnd=error.End;
                    box.SelectedText=word;
                };
                menu.Items.Insert(0,item);
            }
        }
        catch(Exception ex) {Error(ex.Message);}
    }
}
