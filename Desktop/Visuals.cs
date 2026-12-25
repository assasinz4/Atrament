global using Avalonia;
global using Page = Atrament.Core.Page;
global using View = Atrament.Core.View;
global using Avalonia.Controls;
global using Avalonia.Layout;
global using Avalonia.Media;
global using Avalonia.Styling;
global using Avalonia.Threading;
global using Atrament.Core;
using Avalonia.Automation;

namespace Atrament;

internal sealed partial class Shell
{
    private bool dark => ActualThemeVariant == ThemeVariant.Dark;
    private InterfaceDesign Design => InterfaceDesign.Get(prefs.Interface);
    private InterfaceColors Palette => Design.Colors(dark);
    private bool HighContrast => Application.Current?.PlatformSettings?.GetColorValues().ContrastPreference==Avalonia.Platform.ColorContrastPreference.High;
    private IBrush Paper => HighContrast ? dark?Brushes.Black:Brushes.White : Brush.Parse(Palette.Paper);
    private IBrush Side => HighContrast ? Paper : Brush.Parse(Palette.Side);
    private IBrush Rule => HighContrast ? Ink : Brush.Parse(Palette.Line);
    private IBrush Ink => HighContrast ? dark?Brushes.White:Brushes.Black : Brush.Parse(Palette.Text);
    private IBrush Muted => HighContrast ? Ink : Brush.Parse(Palette.Muted);
    private IBrush Accent => HighContrast ? Ink : Brush.Parse(Palette.Accent);
    private IBrush Tint => HighContrast ? dark?Brush.Parse("#303030"):Brush.Parse("#D5D5D5") : Brush.Parse(Palette.Selection);
    private FontFamily InterfaceFont => Design.Font.Length>0 && FontManager.Current.SystemFonts.Any(f=>f.Name==Design.Font)
        ? new FontFamily(Design.Font) : FontFamily.Default;

    private TextBlock Label(string text, double size=14, IBrush? color=null, bool bold=false) => new()
    {
        Text=text, FontSize=size, Foreground=color ?? Ink, VerticalAlignment=VerticalAlignment.Center,
        FontWeight=bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming=TextTrimming.CharacterEllipsis
    };

    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation=Orientation.Horizontal, Spacing=6, VerticalAlignment=VerticalAlignment.Center };
        foreach (var control in controls) row.Children.Add(control);
        return row;
    }

    private static Grid GridOf(string cols,string rows,params (Control Child,int Col,int Row)[] cells)
    {
        var grid = new Grid { ColumnDefinitions=new ColumnDefinitions(cols), RowDefinitions=new RowDefinitions(rows) };
        foreach (var cell in cells)
        {
            Grid.SetColumn(cell.Child,cell.Col);
            Grid.SetRow(cell.Child,cell.Row);
            grid.Children.Add(cell.Child);
        }
        return grid;
    }

    private Button ActionButton(string title, Action action, string? symbol=null, bool iconOnly=false, bool primary=false)
    {
        var button = new Button
        {
            Background=primary ? Accent : Brushes.Transparent, Foreground=primary ? Side : Ink,
            Padding=new Thickness(iconOnly ? 7 : 10,Design.ActionHeight>=32?7:5), CornerRadius=new CornerRadius(Design.Radius),
            VerticalContentAlignment=VerticalAlignment.Center, MinHeight=Design.ActionHeight, FontSize=14
        };
        if (symbol == null) button.Content=title;
        else
        {
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Data=Geometry.Parse(Icons[symbol]), Stroke=button.Foreground, StrokeThickness=1.55,
                StrokeLineCap=PenLineCap.Round, StrokeJoin=PenLineJoin.Round, Width=Design.IconSize, Height=Design.IconSize
            };
            button.Content=iconOnly ? icon : Row(icon,Label(title,14,button.Foreground,primary));
        }
        AutomationProperties.SetName(button,title);
        if (iconOnly) ToolTip.SetTip(button,title);
        button.Click += (_,_) => Guard(action);
        return button;
    }

    private static void Menu(Button anchor, params (string Text,Action Run)[] entries)
    {
        var menu = new MenuFlyout();
        foreach (var entry in entries)
        {
            var item = new MenuItem { Header=entry.Text };
            item.Click += (_,_) => entry.Run();
            menu.Items.Add(item);
        }
        anchor.Flyout=menu;
    }

    private static readonly Dictionary<string,string> Icons = new()
    {
        ["appearance"]="M2 3 H18 V16 H2 Z M2 7 H18 M7 7 V16 M8 19 H12",
        ["findIcon"]="M14 8 A6 6 0 1 1 2 8 A6 6 0 1 1 14 8 M12.5 12.5 L18 18",
        ["locked"]="M6 9 V6 A4 4 0 0 1 14 6 V9 M4 9 H16 V18 H4 Z M10 12 V15",
        ["detach"]="M9 4 H3 V17 H16 V11 M9 11 L17 3 M11 3 H17 V9",
        ["network"]="M6 5 L14 9 M6 15 L14 11 M4 7 V13 M2 5 A2 2 0 1 1 6 5 A2 2 0 1 1 2 5 M2 15 A2 2 0 1 1 6 15 A2 2 0 1 1 2 15 M14 10 A2 2 0 1 1 18 10 A2 2 0 1 1 14 10",
        ["plus"]="M10 3 V17 M3 10 H17",
        ["entities"]="M10 2 L18 6 V14 L10 18 L2 14 V6 Z M2 6 L10 10 L18 6 M10 10 V18",
        ["linked"]="M8 12 L12 8 M6 8 L4 10 A4 4 0 0 0 10 16 L12 14 M8 6 L10 4 A4 4 0 0 1 16 10 L14 12",
        ["tasks"]="M3 3 H17 V17 H3 Z M6 10 L9 13 L14 7",
        ["inspector"]="M2 3 H18 V17 H2 Z M12 3 V17",
        ["sheet"]="M2 3 H18 V17 H2 Z M2 8 H18 M2 13 H18 M8 3 V17", 
        ["file"]="M6 10 L12 4 C16 0 21 5 17 9 L9 17 C4 22 -1 15 3 11 L11 3 M6 10 C3 14 7 16 9 13 L15 7",
        ["download"]="M10 2 V13 M5 9 L10 14 L15 9 M3 14 V18 H17 V14",
        ["markdown"]="M2 15 V5 L6 11 L10 5 V15 M15 5 V15 M12 12 L15 15 L18 12",
        ["undo"]="M8 4 L3 9 L8 14 M3 9 H12 C18 9 18 16 16 17",
        ["redo"]="M12 4 L17 9 L12 14 M17 9 H8 C2 9 2 16 4 17",
        ["expanded"]="M5 8 L10 13 L15 8",
        ["folded"]="M8 5 L13 10 L8 15",
        ["pages"]="M4 2 H12 L16 6 V18 H4 Z M11 2 V7 H16 M7 11 H13 M7 14 H11",
        ["favorites"]="M10 2 L12.6 7.1 L18 8 L14 12 L15 18 L10 15 L5 18 L6 12 L2 8 L7.4 7.1 Z",
        ["trash"]="M2 5 H18 M7 5 V2 H13 V5 M4 5 L5 18 H15 L16 5 M8 9 V14 M12 9 V14",
        ["toggle"]="M2 3 H18 V17 H2 Z M7 3 V17",
        ["settings"]="M2 6 H5 M9 6 H18 M5 4 H9 V8 H5 Z M2 14 H11 M15 14 H18 M11 12 H15 V16 H11 Z",
        ["more"]="M4 10 h.5 M10 10 h.5 M16 10 h.5",
        ["workspace"]="M2 4 H8 L10 6 H18 V17 H2 Z M2 9 H18",
        ["paragraph"]="M3 4 H17 M3 10 H17 M3 16 H12",
        ["heading"]="M4 3 V17 M16 3 V17 M4 10 H16",
        ["task"]="M3 3 H17 V17 H3 Z M6 10 L9 13 L14 7",
        ["quote"]="M3 6 H8 V11 L5 15 M3 6 V11 H8 M12 6 H17 V11 L14 15 M12 6 V11 H17",
        ["close"]="M5 5 L15 15 M5 15 L15 5"
    };
}
