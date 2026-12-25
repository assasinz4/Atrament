using System.Text;
using Atrament.Core;
using Microsoft.Data.Sqlite;

internal static class EncryptionChecks
{
    public static void Run(string root)
    {
        root = Directory.CreateDirectory(Path.Combine(root,"encryption")).FullName;
        const string password = "Kış güneşi # 'ü' & + %";
        const string privateText = "workspace-body-marker-7676";
        var clear = Path.Combine(root,"Plain.atrament");
        var encrypted = Path.Combine(root,"Şifre # % & kopya.atrament");
        var backup = Path.Combine(root,"Backup.atrament");
        var imported = Path.Combine(root,"Import.atrament");
        var fresh = Path.Combine(root,"New.atrament");
        var attachment = Encoding.UTF8.GetBytes("workspace-attachment-marker-0157");
        Guid page;
        Guid id;
        using (var workspace = Workspace.Create(clear,"Original"))
        {
            var doc = workspace.Save(Page.New() with { Blocks = [Block.New().Edit(privateText)] });
            doc = workspace.Attach(doc,"attachment.txt",attachment);
            page = doc.Id;
            workspace.EncryptCopy(encrypted,password);
            Assert(!workspace.IsEncrypted && workspace.Load(page).Blocks[0].Text == privateText,
                "encrypted copy preserves the source");
            try { workspace.EncryptCopy(encrypted,password); throw new Exception("Destination overwrite"); }
            catch (IOException) { }
        }

        Reject(()=>Workspace.Open(encrypted));
        Reject(()=>Workspace.Open(encrypted,"incorrect-password"));
        Assert(File.ReadAllBytes(encrypted).AsSpan().IndexOf(Encoding.UTF8.GetBytes(privateText)) < 0, "workspace body absent from disk");
        Assert(File.ReadAllBytes(encrypted).AsSpan().IndexOf(attachment) < 0, "attachment absent from disk");

        using (var workspace = Workspace.Open(encrypted,password))
        {
            id = workspace.Id;
            var doc = workspace.Load(page);
            Assert(workspace.IsEncrypted && doc.Blocks[0].Text == privateText &&
                workspace.ReadAsset(doc.Blocks[^1]).SequenceEqual(attachment), "unlock with password and preserve attachments");
            var blocks = doc.Blocks.ToArray();
            blocks[0] = blocks[0].Edit("Saved after unlock");
            workspace.Save(doc with { Blocks=blocks });
            workspace.Backup(backup);
        }

        Reject(()=>Workspace.Open(backup));
        using (var workspace = Workspace.Open(backup,password))
            Assert(workspace.Id == id && workspace.Load(page).Blocks[0].Text == "Saved after unlock", "encrypted backup captures edits");

        Workspace.ImportCopy(encrypted,imported,password);
        Reject(()=>Workspace.Open(imported));
        using (var workspace = Workspace.Open(imported,password))
            Assert(workspace.Id != id && workspace.Load(page).Blocks[0].Text == "Saved after unlock", "encrypted import with independent identity");

        using (var workspace = Workspace.Create(fresh,"New",password))
            workspace.Save(Page.New() with {Title=privateText});
        Reject(()=>Workspace.Open(fresh));
        using (var workspace = Workspace.Open(fresh,password))
            Assert(workspace.List().Single().Title == privateText, "new encrypted workspace round trip");

        // A plain SQLite connection cannot read workspace tables, independently of the app's unlock prompt.
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {DataSource=encrypted,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM workspace";
        try { command.ExecuteScalar(); throw new Exception("Unkeyed SQLite read succeeded"); }
        catch (SqliteException error) when (error.SqliteErrorCode == 26) { Console.WriteLine("PASS encryption rejected unkeyed SQLite read"); }

        Assert(!Directory.EnumerateFiles(root,"*.tmp*").Any(),"no leftover staged files");
    }

    private static void Reject(Func<Workspace> open)
    {
        try { using var workspace = open(); throw new Exception("Unkeyed or incorrect password opened a workspace"); }
        catch (WorkspaceUnlockException) { Console.WriteLine("PASS encryption rejected missing or wrong password"); }
    }

    private static void Assert(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        Console.WriteLine("PASS encryption " + label);
    }
}

