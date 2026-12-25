using Atrament.Core;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Page = Atrament.Core.Page;

namespace Atrament.UiChecks;

internal static class EncryptionUi
{
    public static async Task Run(IClassicDesktopStyleApplicationLifetime life)
    {
        const string password = "Otuz kapılı eski kale";
        new Preferences(Spelling:"off").Write();
        var path = Path.Combine(Preferences.Folder,"Protected.atrament");
        using (var workspace = Workspace.Create(path,"Protected",password))
            workspace.Save(Page.New() with { Title="Gizli başlık", Blocks=[Block.New().Edit("Gizli belge")] });

        var shell = new Shell(path);
        shell.Show();
        var dialog = await WaitFor(()=>life.Windows.SingleOrDefault(w=>w.Name=="WorkspacePassword"));
        TextBox Field(Window window) => window.GetVisualDescendants().OfType<TextBox>().Single(x=>x.Name=="WorkspacePassphrase");
        Button Submit(Window window) => window.GetVisualDescendants().OfType<Button>().Single(x=>x.Name=="SubmitWorkspacePassword");
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Field(dialog).Text = "Yanlış parola";
        Click(Submit(dialog));
        Assert(dialog.IsVisible && dialog.GetVisualDescendants().OfType<TextBlock>().Any(x=>x.Text=="Parola yanlış veya dosya hasarlı."),
            "wrong password keeps the unlock dialog open");
        Field(dialog).Text = password;
        Click(Submit(dialog));
        await WaitFor(()=>shell.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(x=>x.Text=="Gizli belge"));
        Assert(!dialog.IsVisible, "correct password opens the workspace");

        var menu = shell.GetVisualDescendants().OfType<Button>().Select(x=>x.Flyout).OfType<MenuFlyout>()
            .First(x=>x.Items.OfType<MenuItem>().Any(y=>Equals(y.Header,"Çalışma alanını kilitle")));
        menu.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,"Çalışma alanını kilitle"))
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var recent = await WaitFor(()=>shell.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(x=>AutomationProperties.GetName(x)=="Protected"));
        Assert(!shell.GetVisualDescendants().OfType<TextBox>().Any(x=>x.Text=="Gizli belge"),"lock returns to home and closes document");
        Click(recent);
        dialog = await WaitFor(()=>life.Windows.SingleOrDefault(w=>w.Name=="WorkspacePassword"));
        Assert(string.IsNullOrEmpty(Field(dialog).Text),"recent workspace requests the password again");
        dialog.Close();
        await Task.Delay(90);
        Assert(!shell.GetVisualDescendants().OfType<TextBox>().Any(x=>x.Text=="Gizli belge"),"cancel keeps workspace locked");
        shell.Close();
    }

    private static async Task<T> WaitFor<T>(Func<T?> find) where T : class
    {
        for (var attempt=0; attempt<45; attempt++)
        {
            if (find() is { } match) return match;
            await Task.Delay(50);
        }
        throw new InvalidOperationException("Expected encryption UI did not appear.");
    }

    private static void Assert(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS encryption UI " + label);
    }
}

