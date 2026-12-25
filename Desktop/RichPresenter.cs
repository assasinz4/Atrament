using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;

namespace Atrament;

internal sealed class RichPresenter : TextPresenter
{
    private IReadOnlyList<SpanStyle> spans=[];

    public void ApplyStyles(IReadOnlyList<SpanStyle> value)
    {
        spans=value;
        InvalidateTextLayout();
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override TextLayout CreateTextLayout()
    {
        // Use the native editor's measurement constraints and composition handling.
        var original=base.CreateTextLayout();
        if (spans.Count==0 || string.IsNullOrEmpty(Text) || !string.IsNullOrEmpty(PreeditText) ||
            spans[^1].End>Text.Length) return original;
        using (original)
        {
            var runs=new List<ValueSpan<TextRunProperties>>();
            foreach (var span in spans)
            {
                var flags=span.Style;
                var face=new Typeface(flags.HasFlag(StyleFlags.Code)?new FontFamily("Consolas"):FontFamily, flags.HasFlag(StyleFlags.Italic) ? FontStyle.Italic : FontStyle,
                    flags.HasFlag(StyleFlags.Bold) ? FontWeight.Bold : FontWeight,FontStretch);
                var lines=new TextDecorationCollection();
                if (flags.HasFlag(StyleFlags.Underline)) lines.Add(TextDecorations.Underline[0]);
                if (flags.HasFlag(StyleFlags.Strike)) lines.Add(TextDecorations.Strikethrough[0]);
                var highlight=flags.HasFlag(StyleFlags.Highlight) ? Brush.Parse("#70D9A833") : null;
                var props=new GenericTextRunProperties(face,FontSize,lines,Foreground,highlight);
                runs.Add(new(span.Start,span.Length,props));
            }
            return new TextLayout(Text,new Typeface(FontFamily,FontStyle,FontWeight,FontStretch),FontSize,Foreground,
                textAlignment:TextAlignment,textWrapping:TextWrapping,flowDirection:FlowDirection,
                maxWidth:original.MaxWidth,maxHeight:original.MaxHeight,lineHeight:LineHeight,
                letterSpacing:LetterSpacing,textStyleOverrides:runs);
        }
    }

    public static void Attach(TextBox field,Block block)
    {
        field.ClearSelectionOnLostFocus=false;
        field.Template=new FuncControlTemplate<TextBox>((box,scope)=>
        {
            var presenter=new RichPresenter
            {
                Name="PART_TextPresenter", TextWrapping=TextWrapping.Wrap,
                Foreground=box.Foreground, CaretBrush=box.Foreground,
                SelectionBrush=Brush.Parse("#804A82C8"),
                FontFamily=box.FontFamily, FontWeight=box.FontWeight, FontStyle=box.FontStyle, FontSize=box.FontSize,
                FlowDirection=box.FlowDirection,
                [!TextProperty]=box[!TextBox.TextProperty],
                [!SelectionStartProperty]=box[!TextBox.SelectionStartProperty],
                [!SelectionEndProperty]=box[!TextBox.SelectionEndProperty],
                [!CaretIndexProperty]=box[!TextBox.CaretIndexProperty],
                ShowSelectionHighlight=true,TextAlignment=box.TextAlignment,LineHeight=box.LineHeight
            };
            presenter.ApplyStyles(block.Spans);
            scope.Register(presenter.Name,presenter);
            var hint=new TextBlock { [!TextBlock.TextProperty]=box[!TextBox.PlaceholderTextProperty],
                Foreground=box.PlaceholderForeground,FontSize=box.FontSize,IsHitTestVisible=false };
            var scroll=new ScrollViewer
            {
                Name="PART_ScrollViewer",HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                Content=new Grid { Children={hint,presenter,new TextMarks(presenter)
                    { IsHitTestVisible=false,Links=block.References,Urls=block.Urls??[] }} }
            };
            scope.Register(scroll.Name,scroll);
            return new Border { Background=Brushes.Transparent,Padding=box.Padding,Child=scroll };
        });
    }
}
