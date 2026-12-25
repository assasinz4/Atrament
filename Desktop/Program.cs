using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using System.Text.Json;

namespace Atrament;

internal sealed class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            if(UpdateSource.InstalledExecutable(Preferences.Read().Updates) is string executable)
            {
                var start=new System.Diagnostics.ProcessStartInfo(executable) {UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(executable)!};
                if(args.Length>0)start.ArgumentList.Add(args[0].StartsWith("atrament://",StringComparison.OrdinalIgnoreCase)?args[0]:Path.GetFullPath(args[0]));
                if(System.Diagnostics.Process.Start(start)!=null)return;
            }
        }
        catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Shell(desktop.Args?.FirstOrDefault());
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed record Preferences(string Language = "tr", string Theme = "dark", string? Path = null, Guid? LastPage = null,
    bool Inspector=true,bool Collapsed=false,double SidebarWidth=262,string Spelling="tr",bool StartHome=true,string[]? Recent=null,UpdateSettings? Updates=null,Dictionary<string,string>? Shortcuts=null,
    InterfaceKind Interface=InterfaceKind.Classic, Dictionary<InterfaceKind,string>? InterfaceThemes=null,bool SelectionTools=false)
{
    public static string Folder { get; internal set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Project Serein", "Atrament");
    private static string FileName => System.IO.Path.Combine(Folder,"preferences.json");

    internal static bool Exists => File.Exists(FileName);

    public static Preferences Read()
    {
        Directory.CreateDirectory(Folder);
        return File.Exists(FileName)
            ? JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName)) ?? throw new InvalidDataException()
            : new();
    }

    public void Write()
    {
        var tmp = FileName + Guid.NewGuid() + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this));
        File.Move(tmp, FileName, true);
    }
}
