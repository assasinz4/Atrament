using Atrament.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Page = Atrament.Core.Page;
using View = Atrament.Core.View;

namespace Atrament.UiChecks;

internal static class InterfacesUi
{
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        Check(InterfaceDesign.Recommendations(true,false,false,"")[0]==InterfaceKind.Windows &&
            InterfaceDesign.Recommendations(false,true,false,"")[0]==InterfaceKind.Mac &&
            InterfaceDesign.Recommendations(false,false,true,"ubuntu:GNOME")[0]==InterfaceKind.Gnome &&
            InterfaceDesign.Recommendations(false,false,true,"KDE:Plasma")[0]==InterfaceKind.Plasma &&
            InterfaceDesign.Recommendations(false,false,true,"X-Cinnamon")[0]==InterfaceKind.Cinnamon,
            "host and Linux desktop recommendations");

        var shell=new Shell(null);
        shell.Show();
        Task<Window> Gallery()=>WaitFor(()=>life.Windows.FirstOrDefault(w=>w.Name=="InterfaceGallery"));
        var onboarding=await Gallery();
        Check(Find<RadioButton>(onboarding).First().Name=="Choose"+InterfaceDesign.RecommendedForHost()[0],
            "first launch presents the host recommendation");
        var showAll=Find<ToggleButton>(onboarding).Single(b=>b.Name=="SeeAllInterfaces");
        showAll.IsChecked=true;
        await Task.Delay(130);
        Check(Find<RadioButton>(onboarding).Count()==6 && Find<Image>(onboarding).Count(image=>image.Source!=null)==6,
            "all six designs and workspace screenshots available from one host");
        SavePreview(onboarding,"gallery");
        onboarding.Close();
        var home=Find<Button>(shell).Single(x=>x.Name=="OpenInterfaceGallery");
        Click(home);
        var startupGallery=await Gallery();
        startupGallery.Close();
        Check(home.IsEffectivelyVisible,"startup gallery entry");
        shell.Close();

        var path=Path.Combine(Preferences.Folder,"Atlas of Ember Bay.atrament");
        Guid opening;
        using(var workspace=Workspace.Create(path,"Atlas of Ember Bay"))
        {
            var sources=workspace.Save(Page.New() with {Title="Source notebook",Starred=true,
                Blocks=[Block.New(BlockTypes.Heading).Edit("Survey logs"),Block.New().Edit("Interviews · 14 October"),Block.New(BlockTypes.Sheet)]});
            var folder=workspace.Save(Page.New() with {Title="Field notes",Folder=true});
            var linked=Block.New().Edit("Logbook and chart");
            var chapter=workspace.Save(Page.New() with {
                Title="Ember Bay · Route notes",Parent=folder.Id,
                Blocks=[
                    Block.New(BlockTypes.Heading).Edit("Arrival at the north quay"),
                    Block.New().Edit("We reached the harbour just before dawn. The eastern channel was still dark, but a light on the quay marked the way in."),
                    Block.New().Edit("Mara took the sounding line while Ren noted the names of the boats moored along the breakwater."),
                    NoteLinks.Insert(linked,0,7,new(sources.Id,sources.Blocks[0].Id),"Logbook"),
                    Block.New(BlockTypes.Heading).Edit("Supplies and watch rotation") with {Layout=new(Level:2)},
                    Block.New(BlockTypes.Sheet) with {Text="Watch\tCrew\tTime\nFirst\tMara\t06:00\nSecond\tRen\t10:00"},
                    ..Enumerable.Range(1,19).Select(i=>Block.New().Edit($"Field note {i}. The tide turned before the ridge came into view."))]});
            opening=chapter.Id;
        }
        new Preferences(Path:path,LastPage:opening,Spelling:"off").Write();
        shell=new Shell(path);
        shell.Show();
        await WaitFor(()=>Find<ScrollViewer>(shell).FirstOrDefault(s=>s.Name=="DocumentScroll"));
        Click(PageButton("Source notebook"));await Task.Delay(140);
        Click(PageButton("Ember Bay · Route notes"));await Task.Delay(160);
        var field=BodyField();
        field.Focus();field.CaretIndex=15;field.SelectionStart=6;field.SelectionEnd=15;
        Find<ScrollViewer>(shell).Single(s=>s.Name=="DocumentScroll").Offset=new Vector(0,18);

        Button PageButton(string title)=>Find<Button>(shell).First(b=>AutomationProperties.GetName(b)==title);
        TextBox BodyField()=>Find<TextBox>(shell).FirstOrDefault(x=>x.Text?.StartsWith("We reached the harbour",StringComparison.Ordinal)==true)
            ??throw new InvalidOperationException("Missing active document. "+string.Join(" / ",Find<TextBlock>(shell).Select(x=>x.Text).Where(x=>!string.IsNullOrEmpty(x)).Take(45)));
        async Task Apply(InterfaceKind kind,int mode)
        {
            var settings=Find<Button>(shell).First(b=>AutomationProperties.GetName(b)=="Ayarlar");
            var item=((MenuFlyout)settings.Flyout!).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"Arayüz ve görünüm"));
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var gallery=await Gallery();
            Find<ToggleButton>(gallery).Single(b=>b.Name=="SeeAllInterfaces").IsChecked=true;
            Find<RadioButton>(gallery).Single(b=>b.Name=="Choose"+kind).IsChecked=true;
            Find<ComboBox>(gallery).Single(b=>b.Name=="InterfaceAppearance").SelectedIndex=mode;
            Click(Find<Button>(gallery).Single(b=>b.Name=="ApplyInterface"));
            await WaitFor(()=>!gallery.IsVisible && shell.RequestedThemeVariant==(mode switch
                {1=>ThemeVariant.Light,2=>ThemeVariant.Dark,_=>ThemeVariant.Default})?shell:null);
            await WaitFor(()=>{
                shell.UpdateLayout();
                return Find<TextBox>(shell).FirstOrDefault(x=>x.Text?.StartsWith("We reached the harbour",StringComparison.Ordinal)==true);
            });
            await Task.Delay(75);
        }

        foreach(var design in InterfaceDesign.All)
        {
            foreach(var mode in new[]{1,2,0})
            {
                await Apply(design.Kind,mode);
                var expected=mode switch {1=>ThemeVariant.Light,2=>ThemeVariant.Dark,_=>ThemeVariant.Default};
                var tabs=Find<Border>(shell).Single(b=>b.Name=="DocumentTabs");
                var names=Find<Button>(tabs).Select(AutomationProperties.GetName).ToArray();
                Check(shell.RequestedThemeVariant==expected && Preferences.Read().Interface==design.Kind &&
                    Find<Grid>(shell).Any(g=>g.Name==design.Kind+"Workspace") &&
                    names.Contains("Source notebook") && names.Contains("Ember Bay · Route notes") &&
                    BodyField().SelectedText=="ched the " &&
                    Math.Abs(Find<ScrollViewer>(shell).Single(s=>s.Name=="DocumentScroll").Offset.Y-18)<2,
                    design.Name+" "+new[]{"system","light","dark"}[mode]+" preserves tabs and text selection"+
                    $" (theme={shell.RequestedThemeVariant}, style={Preferences.Read().Interface}, tabs={string.Join(",",names)}, selection={BodyField().SelectedText}, scroll={Find<ScrollViewer>(shell).Single(s=>s.Name=="DocumentScroll").Offset.Y})");
                if(mode!=0)SavePreview(shell,design.Kind.ToString().ToLowerInvariant()+"-"+(mode==1?"light":"dark"));
            }
        }

        await Apply(InterfaceKind.Windows,1);
        await Apply(InterfaceKind.Mac,2);
        var saved=Preferences.Read();
        Check(saved.InterfaceThemes?[InterfaceKind.Windows]=="light" && saved.InterfaceThemes?[InterfaceKind.Mac]=="dark",
            "appearance settings are remembered per design");
        shell.Close();
        await Task.Delay(120);

        shell=new Shell(path);shell.Show();
        await WaitFor(()=>{
            shell.UpdateLayout();
            return Find<TextBox>(shell).FirstOrDefault(x=>x.Text?.StartsWith("We reached the harbour",StringComparison.Ordinal)==true);
        });
        Check(Find<Grid>(shell).Any(g=>g.Name=="MacWorkspace"),"last interface survives restart");
        Check(shell.RequestedThemeVariant==ThemeVariant.Dark && BodyField().Text!.StartsWith("We reached the harbour"),
            "switch survives restart without changing document");
        shell.Close();
    }

    private static IEnumerable<T> Find<T>(Visual root) => root.GetVisualDescendants().OfType<T>();
    private static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static async Task<T> WaitFor<T>(Func<T?> find) where T:class
    {
        for(int i=0;i<35;i++)
        {
            if(find() is {} value)return value;
            await Task.Delay(60);
        }
        throw new InvalidOperationException("Expected interface control did not appear.");
    }
    private static void Check(bool ok,string test)
    {
        if(!ok)throw new InvalidOperationException(test);
        Console.WriteLine("PASS interface "+test);
    }
    private static void SavePreview(Window window,string name)
    {
        var folder=Environment.GetEnvironmentVariable("ATRAMENT_INTERFACE_PREVIEWS");
        if(string.IsNullOrWhiteSpace(folder))return;
        Directory.CreateDirectory(folder);
        if(window.Content is not Control view)return;
        using var bitmap=new RenderTargetBitmap(new PixelSize((int)view.Bounds.Width,(int)view.Bounds.Height));
        bitmap.Render(view);
        bitmap.Save(Path.Combine(folder,name+".png"));
    }
}

