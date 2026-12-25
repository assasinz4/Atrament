using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace Atrament;

// Draw in layout coordinates so line wrapping and Unicode hit testing stay with Avalonia.
internal sealed class TextMarks(RichPresenter presenter) : Control
{
    internal IReadOnlyList<TextLink> Links { get; set; }=[];
    internal IReadOnlyList<UrlSpan> Urls {get;set;}=[];
    internal WordRange[] Errors {get;set;}=[];
    internal string? LastChecked {get;set;}

    public override void Render(DrawingContext context)
    {
        if(!string.IsNullOrEmpty(presenter.PreeditText)) return;
        var layout=presenter.TextLayout;
        var length=presenter.Text?.Length??0;
        var dark=ActualThemeVariant==ThemeVariant.Dark;
        var pen=new Pen(Brush.Parse(dark ? "#8B9CA5B8" : "#84616F84"),1,DashStyle.Dot);
        var linkPen=new Pen(Brush.Parse(dark ? "#9CC4FB" : "#3662A1"),1.25);
        void Underline(int start,int count,Pen stroke)
        {
            if (start<0 || start+count>length) return;
            foreach(var rect in layout.HitTestTextRange(start,count))
                context.DrawLine(stroke,new Point(rect.Left,rect.Bottom-1),new Point(rect.Right,rect.Bottom-1));
        }
        foreach(var error in Errors) Underline(error.Start,error.Length,pen);
        foreach(var link in Links) Underline(link.Start,link.Length,linkPen);
        foreach(var url in Urls) Underline(url.Start,url.Length,linkPen);
    }
}

internal sealed partial class Shell
{
    private Spelling? spelling;
    private CancellationTokenSource? checking;
    private void UpdateSpelling(bool force=false)
    {
        checking?.Cancel();
        checking?.Dispose();
        checking=new CancellationTokenSource();
        var token=checking.Token;
        if(page==null) return;
        var snapshot=page;
        var language=prefs.Spelling;
        async Task Check()
        {
            try
            {
                await Task.Delay(270,token);
                spelling??=new Spelling(language);
                for(int i=0;i<snapshot.Blocks.Count;i++)
                {
                    token.ThrowIfCancellationRequested();
                    if (snapshot.Blocks[i].Kind is BlockTypes.Sheet or BlockTypes.File or BlockTypes.Markdown) continue;
                    var marks=fields[i].GetVisualDescendants().OfType<TextMarks>().FirstOrDefault();
                    if(marks==null || (!force && marks.LastChecked==snapshot.Blocks[i].Text)) continue;
                    var errors=await spelling.Check(snapshot.Blocks[i].Text,token);
                    token.ThrowIfCancellationRequested();
                    marks.Errors=errors;
                    marks.LastChecked=snapshot.Blocks[i].Text;
                    marks.InvalidateVisual();
                }
            }
            catch(OperationCanceledException) {}
            catch(Exception ex) { if(!token.IsCancellationRequested) Error(ex.Message); }
        }
        _=Check();
    }

    private void SpellOptions()
    {
        var codes=new[]{"tr","en","off"};
        var choice=Choices(new[]{"Türkçe","English",t["spellOff"]},Math.Max(0,Array.IndexOf(codes,prefs.Spelling)));
        var help=Label(t["dictionaryHelp"],13,Muted);
        help.TextWrapping=TextWrapping.Wrap;
        Form(t["spelling"],new StackPanel { Children={Input("spelling",choice),help} },()=>
        {
            spelling=null;
            SetPrefs(prefs with {Spelling=codes[choice.SelectedIndex]});
            return true;
        });
    }
}
