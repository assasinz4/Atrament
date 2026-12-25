using Avalonia.Automation;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Atrament;

internal sealed partial class Shell
{
    private string InterfaceGalleryName=>L("Arayüz ve görünüm","Interface and appearance");
    private static readonly string[] AppearanceModes=["system","light","dark"];

    private void OpenInterfaceGallery(bool firstLaunch=false)
    {
        if(!Flush())return;
        CaptureSpot();
        var editorState=CaptureEditorView();
        var suggested=InterfaceDesign.RecommendedForHost();
        var selected=firstLaunch?suggested[0]:Design.Kind;
        var modes=prefs.InterfaceThemes==null?new Dictionary<InterfaceKind,string>():new(prefs.InterfaceThemes);
        modes[Design.Kind]=prefs.Theme;
        bool showAll=false,choosing=false;
        var window=Dialog09(InterfaceGalleryName,890,630);
        window.Name="InterfaceGallery";window.MinWidth=550;window.MinHeight=458;
        window.FontFamily=InterfaceFont;
        var previews=new WrapPanel {Name="InterfacePreviews",ItemWidth=253};
        var scroll=new ScrollViewer {Content=previews,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var all=new ToggleButton {Name="SeeAllInterfaces",Content=L("Tüm arayüzleri gör","See all interfaces")};
        var images=new Dictionary<(InterfaceKind,bool),Bitmap>();
        IImage Preview(InterfaceKind kind,string mode)
        {
            bool darkPreview=mode switch {"dark"=>true,"light"=>false,_=>SystemDark()};
            var key=(kind,darkPreview);
            if(!images.TryGetValue(key,out var bitmap))images[key]=bitmap=LoadPreview(kind,darkPreview);
            return bitmap;
        }
        window.Closed+=(_,_)=>{foreach(var bitmap in images.Values)bitmap.Dispose();};
        var theme=Choices(AppearanceModes.Select(mode=>t[mode]));
        theme.Name="InterfaceAppearance";theme.MinWidth=122;
        AutomationProperties.SetName(theme,L("Görünüm","Appearance"));

        string GetMode(InterfaceKind kind)=>modes.GetValueOrDefault(kind)??prefs.Theme;
        void SetSelection(InterfaceKind kind)
        {
            selected=kind;
            choosing=true;
            var index=Array.IndexOf(AppearanceModes,GetMode(kind));
            theme.SelectedIndex=index<0?0:index;
            choosing=false;
            foreach(var radio in previews.Children.OfType<RadioButton>())
                if(radio.Tag is InterfaceKind value && value==kind)radio.IsChecked=true;
        }
        void Rebuild()
        {
            var include=suggested.Append(selected).Distinct().ToList();
            if(showAll)include.AddRange(InterfaceDesign.All.Select(d=>d.Kind).Except(include));
            previews.Children.Clear();
            foreach(var kind in include)
            {
                var design=InterfaceDesign.Get(kind);
                var description=Label(L(design.Turkish,design.English),12,Muted);
                description.TextTrimming=TextTrimming.None;description.TextWrapping=TextWrapping.Wrap;
                var screenshot=new Image {Source=Preview(kind,GetMode(kind)),Stretch=Stretch.UniformToFill,IsHitTestVisible=false};
                var preview=new Border {Height=123,Child=screenshot,ClipToBounds=true,CornerRadius=new CornerRadius(6),
                    BorderThickness=new Thickness(1),BorderBrush=Rule};
                var header=Label(design.Name,15,Ink,true);
                var radio=new RadioButton {Name="Choose"+kind,Tag=kind,GroupName="Interfaces",
                    Padding=new Thickness(8), Margin=new Thickness(0,0,10,9), VerticalAlignment=VerticalAlignment.Stretch,
                    HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                    Content=new StackPanel {Spacing=6,Children={preview,header,description}}};
                AutomationProperties.SetName(radio,design.Name);
                if(kind==suggested[0])ToolTip.SetTip(radio,L("Sisteminiz için önerilen","Recommended for your system"));
                radio.IsChecked=kind==selected;
                radio.IsCheckedChanged+=(_,_)=>{if(radio.IsChecked==true)SetSelection(kind);};
                previews.Children.Add(radio);
            }
        }
        all.IsCheckedChanged+=(_,_)=>{
            showAll=all.IsChecked==true;
            all.Content=showAll?L("Önerilenleri göster","Show recommended"):L("Tüm arayüzleri gör","See all interfaces");
            Rebuild();
        };
        theme.SelectionChanged+=(_,_)=>{
            if(choosing || theme.SelectedIndex<0)return;
            var mode=AppearanceModes[theme.SelectedIndex];
            modes[selected]=mode;
            foreach(var card in previews.Children.OfType<RadioButton>())
                if(card.Tag is InterfaceKind kind && kind==selected && card.Content is StackPanel stack &&
                    stack.Children.OfType<Border>().FirstOrDefault()?.Child is Image preview)
                    preview.Source=Preview(kind,mode);
        };

        var cancel=ActionButton(firstLaunch?L("Şimdilik geç","Skip for now"):t["cancel"],()=>window.Close());
        cancel.IsCancel=true;
        var apply=ActionButton(L("Uygula","Apply"),()=>{
            var next=prefs with {Interface=selected,Theme=GetMode(selected),InterfaceThemes=modes};
            window.Close();
            Dispatcher.UIThread.Post(()=>Guard(()=>{
                SetPrefs(next,editorState);
            }),DispatcherPriority.Normal);
        },primary:true);
        apply.Name="ApplyInterface";apply.IsDefault=true;
        var suggestedLabel=Label(L("Önerilen","Recommended")+" · "+InterfaceDesign.Get(suggested[0]).Name,13,Muted);
        var heading=new StackPanel {Spacing=8,Children={Label(InterfaceGalleryName,24,Ink,true),suggestedLabel}};
        var bar=GridOf("*,Auto","Auto",(Row(all,Label(L("Görünüm","Appearance"),13,Muted),theme),0,0),(Row(cancel,apply),1,0));
        var layout=GridOf("*","Auto,*,Auto",(heading,0,0),(scroll,0,1),(bar,0,2));
        layout.RowSpacing=13;
        window.Content=new Border {Child=layout,Background=Paper,Padding=new Thickness(20)};
        Rebuild();
        SetSelection(selected);
        _=window.ShowDialog(this);
    }

    private bool SystemDark()=>Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant==Avalonia.Platform.PlatformThemeVariant.Dark;

    private sealed record EditorView(Guid Page,int Block,int Caret,int Start,int End,Atrament.Core.TextRange? Range,
        double Scroll,string? Search,string? Find);
    private EditorView? pendingEditorView;
    private ThemeVariant? drawnTheme;

    private void RedrawAppearance()
    {
        if(!IsVisible)return;
        var snapshot=pendingEditorView??CaptureEditorView();
        Draw();
        RestoreEditorView(snapshot);
    }

    private EditorView? CaptureEditorView()
    {
        if(page==null || lastScroll==null)return null;
        int index=titleWasActive?-1:Math.Clamp(activeBlock,0,Math.Max(0,fields.Count-1));
        var field=index<0?titleBox:fields.ElementAtOrDefault(index);
        if (field==null)return null;
        return new(page.Id,index,field.CaretIndex,field.SelectionStart,field.SelectionEnd,selection,
            lastScroll.Offset.Y,search.Text,findPanel.IsVisible?findInput?.Text:null);
    }

    private void RestoreEditorView(EditorView? snapshot)
    {
        if(snapshot==null || page?.Id!=snapshot.Page)return;
        search.Text=snapshot.Search;
        pendingEditorView=snapshot;
        var stamp=generation;
        Dispatcher.UIThread.Post(()=>{
            if(stamp!=generation || page?.Id!=snapshot.Page)return;
            if(ReferenceEquals(pendingEditorView,snapshot))pendingEditorView=null;
            var field=snapshot.Block<0?titleBox:fields.ElementAtOrDefault(snapshot.Block);
            if (field==null)return;
            if(snapshot.Find!=null)FindOpen(snapshot.Find);
            else
            {
                // Existing session restoration handles sheet cells and their focus.
                if(snapshot.Block<0 || page.Blocks[snapshot.Block].Kind!=BlockTypes.Sheet)
                {
                    int length=field.Text?.Length??0;
                    field.Focus();
                    field.CaretIndex=Math.Clamp(snapshot.Caret,0,length);
                    field.SelectionStart=Math.Clamp(snapshot.Start,0,length);
                    field.SelectionEnd=Math.Clamp(snapshot.End,0,length);
                    if(snapshot.Range!=null)SelectRange(snapshot.Range);
                }
            }
            if(lastScroll!=null)lastScroll.Offset=new Vector(0,snapshot.Scroll);
        },DispatcherPriority.Loaded);
    }

    private static Bitmap LoadPreview(InterfaceKind kind,bool dark)
    {
        var name=kind.ToString().ToLowerInvariant()+"-"+(dark?"dark":"light")+".png";
        using var stream=AssetLoader.Open(new Uri("avares://Atrament/InterfacePreviews/"+name));
        return Bitmap.DecodeToWidth(stream,500);
    }
}
