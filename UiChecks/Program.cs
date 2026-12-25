using Atrament.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Automation;

namespace Atrament.UiChecks;

internal sealed class UiTest : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        var temp=Directory.CreateTempSubdirectory("atrament-ui-");
        Preferences.Folder=temp.FullName;
        try { return AppBuilder.Configure<UiTest>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args); }
        finally { temp.Delete(true); }
    }

    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        var life=(IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
        life.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        life.Startup += async (_,_) =>
        {
            try
            {
                if(life.Args is ["--polish"]){await PolishUi.Run(life);life.Shutdown(0);return;}
                if(life.Args is ["--interfaces"]){await InterfacesUi.Run(life);life.Shutdown(0);return;}
                if(life.Args is ["--encryption"]){await EncryptionUi.Run(life);life.Shutdown(0);return;}
                if(life.Args is ["--links"]){await LinksUi.Run(life);life.Shutdown(0);return;}
                if(life.Args is ["--markdown"]){await MarkdownUi.Run();life.Shutdown(0);return;}
                if(life.Args is ["--nine"]){await NineUi.Run(life);life.Shutdown(0);return;}
                if(life.Args is ["--eight"])
                {
                    await EightUi.Run(life);
                    life.Shutdown(0);
                    return;
                }
                if(life.Args is ["--release"])
                {
                    await ReleaseUi.Run(life);
                    life.Shutdown(0);
                    return;
                }
                if(life.Args is ["--flow"])
                {
                    await EditorFlowChecks.Run();
                    life.Shutdown(0);
                    return;
                }
                new Preferences(StartHome:false).Write();
                var first=new Shell(null);
                first.Show();
                await Task.Delay(500);
                TextBox[] Fields(Shell window)=>window.GetVisualDescendants().OfType<TextBox>().Where(x=>x.FontSize>=16).ToArray();
                var fields=Fields(first);
                fields[0].Text="Okuma günlüğü";
                fields[1].Text="Kitaplar ve araştırma notları";
                fields[1].Focus();
                fields[1].CaretIndex=fields[1].Text!.Length;
                fields[1].RaiseEvent(new Avalonia.Input.TextInputEventArgs
                    { RoutedEvent=Avalonia.Input.InputElement.TextInputEvent, Text="!" });
                if (fields[1].Text!="Kitaplar ve araştırma notları!") throw new Exception("Typing failed");
                fields[1].SelectionStart=0;
                fields[1].SelectionEnd=8;
                void Click(Shell window,string tip)
                {
                    var button=window.GetVisualDescendants().OfType<Button>().First(x=>ToolTip.GetTip(x)?.ToString()==tip);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Click(first,"Kalın · Ctrl+B");
                Click(first,"Vurgula");
                Click(first,"Geri al · Ctrl+Z");
                await Task.Delay(200);
                Click(first,"Yinele · Ctrl+Y");
                await Task.Delay(200);
                var task=first.GetVisualDescendants().OfType<Button>().Single(x=>ToolTip.GetTip(x)?.ToString()=="Görev");
                task.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(300);
                Fields(first)[2].Text="Kaynakları gözden geçir";
                first.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked=true;
                await Task.Delay(800);
                if (!first.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Okuma günlüğü"))
                    throw new Exception("Autosave did not refresh sidebar.");
                first.Close();
                var second=new Shell(null);
                second.Show();
                await Task.Delay(500);
                var restored=Fields(second).Select(x=>x.Text).ToArray();
                if (!restored.SequenceEqual(["Okuma günlüğü","Kitaplar ve araştırma notları!","Kaynakları gözden geçir"]) ||
                    second.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked!=true)
                    throw new Exception("Reopen mismatch: "+string.Join("|",restored));
                var rich=Fields(second)[1].GetVisualDescendants().OfType<RichPresenter>().Single();
                if (rich.TextLayout.TextLines[0].TextRuns.Count<2)
                    throw new Exception("Missing formatted runs");
                Click(second,"Ctrl+N");
                await Task.Delay(150);
                Fields(second)[0].Text="Araştırma";
                Fields(second)[1].Text="İkinci sayfa";
                var tab=second.GetVisualDescendants().OfType<Button>().First(x=>ToolTip.GetTip(x)?.ToString()=="Okuma günlüğü");
                tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(200);
                if (Fields(second)[0].Text!="Okuma günlüğü") throw new Exception("Tab switching failed");
                void ToggleSource()=>second.GetVisualDescendants().OfType<Button>().Single(x=>x.Name=="MarkdownSource")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click(second,"Metin");
                await Task.Delay(150);
                ToggleSource();
                await Task.Delay(150);
                Fields(second)[3].Text="# Okuma listesi\n- Denemeler\n- Şiirler";
                await Task.Delay(200);
                ToggleSource();await Task.Delay(180);
                if (!Fields(second).Any(x=>x.Text=="Şiirler" && !x.IsReadOnly && x.GetVisualDescendants().OfType<RichPresenter>().Any()))
                    throw new Exception("Native Markdown editing failed");
                if (life.Args is ["--preview"])
                {
                    var root=(Control)second.Content!;
                    using var bitmap=new RenderTargetBitmap(new PixelSize((int)root.Bounds.Width,(int)root.Bounds.Height));
                    bitmap.Render(root);
                    bitmap.Save(".local/preview.png");
                }
                Fields(second)[2].Text="Closing";
                second.Close();
                using var db=Workspace.Open(Preferences.Read().Path!);
                var saved=db.Load(db.List().Single(x=>x.Title=="Okuma günlüğü").Id);
                if (saved.Blocks[1].Text!="Closing" || db.List(query:"İkinci").Count!=1) throw new Exception("Close flush failed.");
                if (!saved.Blocks[0].Spans.SequenceEqual([new SpanStyle(0,8,StyleFlags.Bold|StyleFlags.Highlight)]))
                    throw new Exception("Selection format mismatch");
                Console.WriteLine("PASS desktop startup, rich selection, undo, redo, tabs, task, autosave, reopen, immediate close");
                var sample=Path.Combine(Preferences.Folder,"world.atrament");
                using (var world=Workspace.Create(sample,"Kuzey Arşivi"))
                {
                    world.Settings=new(Profile.Worldbuilding,Setup.Defaults(Profile.Worldbuilding));
                    var capital=world.Save(Atrament.Core.Page.New() with { Title="Gümüşliman" });
                    var facts=new Fact[]{
                        new(Guid.NewGuid(),"Unvan","Liman yöneticisi",Since:-320,Until:-270,Source:"Kent arşivi"),
                        new(Guid.NewGuid(),"Yaşadığı yer","",FieldType.Reference,capital.Id,"Sakin") };
                    var captain=world.Save(Atrament.Core.Page.New() with { Title="Deniz Aral", Data=new Details("Karakter","Kaptan","Denizciler","Taslak",facts,new(Role.Character,new(-354,Approximate:true))),
                        Blocks=[Block.New().Edit("Liman defterlerinde ilk kez 320 yılında adı geçer."),Block.New(BlockTypes.Task).Edit("Kaynakları karşılaştır")] });
                    using var fixture=new RenderTargetBitmap(new PixelSize(420,220));
                    var surface=new Border { Background=Avalonia.Media.Brushes.SteelBlue,Width=420,Height=220 };
                    surface.Measure(new Size(420,220));
                    surface.Arrange(new Rect(0,0,420,220));
                    fixture.Render(surface);
                    using var bytes=new MemoryStream();
                    fixture.Save(bytes);
                    captain=world.Attach(captain,"Liman.png",bytes.ToArray());
                    var geo=new GeometryData(captain.Blocks[^1].Id,"region","Kıyı","2000,4000;4500,7000;6000,1000","#AABBCC");
                    world.Save(captain with { Data=captain.Info with {Facts=[..facts,
                        new Fact(Guid.NewGuid(),"Rıhtım","Kıyı",Since:-355,Until:2,Binding:new(Geometry:geo))]} });
                }
                var third=new Shell(sample);
                third.Show();
                await Task.Delay(450);
                Press(third,"Dünya atlası");
                await Task.Delay(400);
                var atlas=life.Windows.Single(x=>x.Title?.StartsWith("Dünya atlası")==true);
                var choose=atlas.GetVisualDescendants().OfType<ComboBox>().First();
                choose.SelectedIndex=2;
                await Task.Delay(250);
                if (!atlas.GetVisualDescendants().OfType<Canvas>().Any(c=>c.Children.OfType<Button>().Count()==2))
                    throw new Exception("Relationship diagram missing");
                choose.SelectedItem="İlişki ağacı";
                await Task.Delay(200);
                if (!atlas.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text?.Contains("└  Gümüşliman")==true))
                    throw new Exception("Explicit tree missing");
                choose.SelectedIndex=0;
                await Task.Delay(250);
                if (life.Args is ["--preview"])
                {
                    var root=(Control)atlas.Content!;
                    using var screenshot=new RenderTargetBitmap(new PixelSize((int)root.Bounds.Width,(int)root.Bounds.Height));
                    screenshot.Render(root);
                    screenshot.Save(".local/atlas.png");
                }
                Press(atlas,"Harita");
                await Task.Delay(600);
                var map=life.Windows.Single(x=>x.Title?.StartsWith("Harita ·")==true);
                if (!map.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Polygon>().Any())
                    throw new Exception("Map region not rendered");
                map.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="MapYear").Text="20";
                Press(map,"Uygula");
                await Task.Delay(200);
                if (map.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Polygon>().Any())
                    throw new Exception("Date filter failed");
                map.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="MapYear").Text="";
                Press(map,"Uygula");
                map.Close();
                await Task.Delay(200);
                Console.WriteLine("PASS atlas, relationship diagram and time-filtered raster map layers");
                if (!third.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Sayfa bilgileri"))
                    throw new Exception("Inspector should be visible on first use");
                await Task.Delay(200);
                if (!third.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Liman yöneticisi"))
                    throw new Exception("Inspector missing");
                Click(third,"Hesap tablosu");
                await Task.Delay(350);
                TextBox Cell(string address)=>third.GetVisualDescendants().OfType<TextBox>().Single(x=>AutomationProperties.GetName(x)==address);
                void Enter(string address,string raw)
                {
                    var cell=Cell(address);
                    cell.Focus();
                    cell.Text=raw;
                }
                Enter("A1","120");
                Enter("A2","80");
                Enter("A3","=SUM(A1:A2)");
                Enter("B1","=A3/2");
                Enter("A2","100");
                Cell("B2").Focus();
                await Task.Delay(550);
                if (Cell("A3").Text!="220" || Cell("B1").Text!="110")
                    throw new Exception("UI calculation failed "+Cell("A3").Text+" / "+Cell("B1").Text);
                if (life.Args is ["--preview"])
                {
                    var root=(Control)third.Content!;
                    using var preview=new RenderTargetBitmap(new PixelSize((int)root.Bounds.Width,(int)root.Bounds.Height));
                    preview.Render(root);
                    preview.Save(".local/world.png");
                }
                var jump=third.GetVisualDescendants().OfType<Button>().First(x=>ToolTip.GetTip(x)?.ToString()?.StartsWith("Yaşadığı yer · Gümüşliman")==true);
                jump.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(200);
                if (Fields(third)[0].Text!="Gümüşliman" || !third.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Sakin"))
                    throw new Exception("Backlink missing");
                void Press(Window window,string caption)=>window.GetVisualDescendants().OfType<Button>()
                    .First(x=>AutomationProperties.GetName(x)==caption).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Press(third,"Tür ve etiketler");
                await Task.Delay(300);
                var details=life.Windows.Single(x=>x.Title=="Tür ve etiketler");
                details.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="EntityKind").Text="Kent";
                Press(details,"Kaydet");
                await Task.Delay(300);
                Press(third,"Özellik ekle");
                await Task.Delay(300);
                var form=life.Windows.Single(x=>x.Title=="Özellik ekle");
                var inputs=form.GetVisualDescendants().OfType<TextBox>().ToArray();
                inputs.Single(x=>x.Name=="FactName").Text="Sokak";
                inputs.Single(x=>x.Name=="FactValue").Text="Çınar";
                Press(form,"Kaydet");
                await Task.Delay(300);
                if (form.IsVisible) throw new Exception("Form validation: "+string.Join("|",form.GetVisualDescendants().OfType<TextBlock>().Select(x=>x.Text)));
                void Key(Avalonia.Input.Key key,Avalonia.Input.KeyModifiers modifiers=0)=>third.RaiseEvent(
                    new Avalonia.Input.KeyEventArgs { RoutedEvent=Avalonia.Input.InputElement.KeyDownEvent,Key=key,KeyModifiers=modifiers });
                Key(Avalonia.Input.Key.F11);
                await Task.Delay(200);
                Press(third,"Odaktan çık · Esc");
                await Task.Delay(200);
                Key(Avalonia.Input.Key.H,Avalonia.Input.KeyModifiers.Control);
                await Task.Delay(450);
                var batch=life.Windows.Single(x=>x.Title?.StartsWith("Toplu işlemler")==true);
                batch.GetVisualDescendants().OfType<CheckBox>().First(x=>x.Content as string=="Tümünü seç").IsChecked=true;
                batch.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="Find").Text="Gümüş";
                batch.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="Replacement").Text="Altın";
                await Task.Delay(200);
                Press(batch,"Önizleme");
                await Task.Delay(200);
                if (!batch.GetVisualDescendants().OfType<TextBox>().Any(x=>x.Text?.Contains("Altınliman")==true))
                    throw new Exception("Batch preview missing");
                var occurrence=batch.GetVisualDescendants().OfType<CheckBox>().First(x=>x.Content is TextBlock label && label.Text?.Contains("【Gümüş】")==true);
                occurrence.IsChecked=false;
                if(batch.GetVisualDescendants().OfType<TextBox>().Any(x=>x.Text?.Contains("Altınliman")==true))
                    throw new Exception("Unchecked match still in preview");
                occurrence.IsChecked=true;
                Console.WriteLine("PASS checkbox updates occurrence preview");
                if (life.Args is ["--preview"])
                {
                    var root=(Control)batch.Content!;
                    using var screenshot=new RenderTargetBitmap(new PixelSize((int)root.Bounds.Width,(int)root.Bounds.Height));
                    screenshot.Render(root);
                    screenshot.Save(".local/batch.png");
                }
                Press(batch,"Uygula");
                await Task.Delay(300);
                if (Fields(third)[0].Text!="Altınliman") throw new Exception("Batch UI commit failed");
                Console.WriteLine("PASS tree, focus mode, multi-select replace preview and commit");
                third.Close();
                using var reopened=Workspace.Open(sample);
                if (reopened.List(View.Entities,"Çınar").SingleOrDefault()?.Title!="Altınliman")
                    throw new Exception("Form save failed: "+System.Text.Json.JsonSerializer.Serialize(reopened.List().Select(x=>reopened.Load(x.Id).Data)));
                if (new Calculation(reopened.LoadSheet).Display(reopened.Sheets().Single().Id,1,0)!="100")
                    throw new Exception("Sheet not saved");
                Console.WriteLine("PASS worldbuilding profile, inspector, navigation, inverse link, sheet UI edits and persisted calculation");
                var linked=Path.Combine(Preferences.Folder,"linked.txt");
                File.WriteAllText(linked,"one");
                var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(linked)));
                SourceMonitor.Set("test",linked);
                if(await SourceMonitor.Check(SourceMonitor.Lookup("test")!,digest)!="sourceSame") throw new Exception("source mismatch");
                File.WriteAllText(linked,"two");
                if(await SourceMonitor.Check(linked,digest)!="sourceChanged") throw new Exception("change undetected");
                File.Delete(linked);
                if(await SourceMonitor.Check(linked,digest)!="sourceMissing") throw new Exception("missing undetected");
                SourceMonitor.Set("test",null);
                Console.WriteLine("PASS local source change, inaccessible source and unlink");
                await EditorFlowChecks.Run();
                await ReleaseUi.Run(life);
                await EightUi.Run(life);
                life.Shutdown(0);
            }
            catch(Exception e) { Console.Error.WriteLine(e); life.Shutdown(1); }
        };
        base.OnFrameworkInitializationCompleted();
    }
}
