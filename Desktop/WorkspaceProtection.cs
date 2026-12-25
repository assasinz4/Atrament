using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed partial class Shell
{
    private string CreateEncryptedName => L("Şifreli çalışma alanı oluştur", "Create encrypted workspace");
    private string EncryptCopyName => L("Şifreli kopya oluştur", "Create encrypted copy");
    private string LockWorkspaceName => L("Çalışma alanını kilitle", "Lock workspace");

    private async Task<Workspace?> OpenWorkspace(string path)
    {
        try { return Workspace.Open(path); }
        catch (WorkspaceUnlockException)
        {
            return await PasswordDialog(L("Çalışma alanının kilidini aç", "Unlock workspace"), path,
                false, password => Workspace.Open(path, password));
        }
    }

    private async Task<Workspace?> ImportWorkspace(string source, string destination)
    {
        if (work is { } current && string.Equals(current.FilePath,source,StringComparison.OrdinalIgnoreCase))
            return current.OpenImportedCopy(destination);

        Workspace Import(string? password)
        {
            Workspace.ImportCopy(source,destination,password);
            return Workspace.Open(destination,password);
        }

        try { return Import(null); }
        catch (WorkspaceUnlockException)
        {
            return await PasswordDialog(t["importWorkspace"], source, false, password => Import(password));
        }
    }

    private async void CreateEncryptedWorkspace(bool copyCurrent = false)
    {
        if (!Flush()) return;
        var source = copyCurrent ? work : null;
        if (copyCurrent && source == null) return;
        try
        {
            var title = source == null ? CreateEncryptedName : EncryptCopyName;
            var picker = await StorageProvider.SaveFilePickerAsync(new()
            {
                Title = title,
                FileTypeChoices = [new("Atrament") { Patterns = ["*.atrament"] }],
                DefaultExtension = "atrament",
                SuggestedFileName = source == null ? "Atrament.atrament" :
                    Path.GetFileNameWithoutExtension(source.FilePath) + ".encrypted.atrament"
            });
            var path = picker?.TryGetLocalPath();
            if (path == null || !Flush()) return;
            if (File.Exists(path)) { Error(t["exists"]); return; }

            var next = await PasswordDialog(title,path,true,password =>
            {
                if (source == null) return Workspace.Create(path,Path.GetFileNameWithoutExtension(path),password);
                source.EncryptCopy(path,password);
                return Workspace.Open(path,password);
            }, source == null ? null : L("Özgün dosya olduğu yerde kalır. Kaydedince şifreli kopya açılır.",
                "The original file stays in place. Saving opens the encrypted copy."));
            if (next != null) SwitchWorkspace(next,createFirstPage: source == null);
        }
        catch (Exception error) { Error(error.Message); }
    }

    private async Task<Workspace?> PasswordDialog(string title, string path, bool confirmPassword,
        Func<string,Workspace> open, string? context = null)
    {
        if (Content == null) Draw();
        var dialog = Dialog09(title, 462, confirmPassword ? 375 : 282);
        dialog.Name = "WorkspacePassword";
        dialog.MinHeight = 240;
        dialog.CanResize = false;
        var password = new TextBox { Name = "WorkspacePassphrase", PasswordChar = '●', MaxLength = 1024 };
        var confirmation = new TextBox { Name = "ConfirmPassphrase", PasswordChar = '●', MaxLength = 1024 };
        var error = Label("",13,Accent);
        error.TextWrapping = TextWrapping.Wrap;
        var body = new StackPanel { Spacing = 11, Margin = new Thickness(20) };
        body.Children.Add(Label(Path.GetFileName(path),15,Ink,true));
        if (context != null) body.Children.Add(new TextBlock { Text = context, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(FieldRow(L("Parola","Password"),password));
        if (confirmPassword)
        {
            body.Children.Add(FieldRow(L("Parolayı doğrula","Confirm password"),confirmation));
            body.Children.Add(new TextBlock
            {
                Text = L("En az 12 karakter kullan. Bu parola unutulursa çalışma alanı açılamaz.",
                    "Use at least 12 characters. You need this password to open the workspace."),
                TextWrapping = TextWrapping.Wrap
            });
        }
        body.Children.Add(error);
        void Submit()
        {
            var value = password.Text ?? "";
            if (string.IsNullOrWhiteSpace(value))
            {
                error.Text = L("Parolayı gir.","Enter the password.");
                return;
            }
            if (confirmPassword)
            {
                try { Workspace.ValidateNewPassword(value); }
                catch (ArgumentException)
                {
                    error.Text = L("Parola en az 12 karakter olmalı.","Use at least 12 characters.");
                    return;
                }
                if (confirmation.Text != value)
                {
                    error.Text = L("Parolalar eşleşmiyor.","The passwords do not match.");
                    return;
                }
            }
            Workspace next;
            try { next = open(value); }
            catch (WorkspaceUnlockException)
            {
                error.Text = L("Parola yanlış veya dosya hasarlı.","The password is incorrect or the file is damaged.");
                password.SelectAll(); password.Focus();
                return;
            }
            catch (Exception problem)
            {
                error.Text = problem.Message;
                return;
            }
            dialog.Close(next);
        }
        var cancel = ActionButton(t["cancel"],()=>dialog.Close());
        cancel.IsCancel = true;
        var submit = ActionButton(confirmPassword ? t["save"] : L("Kilidi aç","Unlock"),Submit,primary:true);
        submit.Name = "SubmitWorkspacePassword"; submit.IsDefault = true;
        var buttons = Row(cancel,submit);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        body.Children.Add(buttons);
        dialog.Content = new ScrollViewer { Content = body };
        dialog.Opened += (_,_)=>password.Focus();
        try { return await dialog.ShowDialog<Workspace?>(this); }
        finally
        {
            password.Text = "";
            confirmation.Text = "";
        }
    }
}

