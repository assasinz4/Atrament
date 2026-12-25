using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed partial class Workspace : IDisposable
{
    private readonly SqliteConnection db;
    private readonly FileStream? writeLease;
    private string? passphrase;
    public bool IsEncrypted => passphrase != null;
    public bool IsReadOnly { get; }
    public long SchemaVersion { get; }
    public string FilePath { get; }
    public Guid Id { get; }
    public string Name { get; private set; }

    private void EnsureWritable()
    {
        if (IsReadOnly) throw new InvalidOperationException("Workspace is open in read-only mode.");
    }

    private static FileStream AcquireWriterLease(string path)
    {
        var leasePath = path + ".lock";
        try
        {
            return new FileStream(leasePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            throw new SqliteException("Workspace is already open for writing by another editor.", SQLitePCL.raw.SQLITE_BUSY);
        }
    }

    private static SqliteConnection Connect(string path, string? password = null, SqliteOpenMode mode = SqliteOpenMode.ReadWrite)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false,
            ForeignKeys = true, DefaultTimeout = 2
        }.ToString());
        try
        {
            db.Open();
            using var cmd = db.CreateCommand();
            if (password != null)
            {
                cmd.CommandText = $"PRAGMA cipher=chacha20; PRAGMA legacy=0; PRAGMA kdf_iter={PasswordIterations};";
                cmd.ExecuteNonQuery();
                cmd.CommandText = $"PRAGMA hexkey='{PasswordHex(password)}'";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT sqlite3mc_version()";
                if (cmd.ExecuteScalar() is not string)
                    throw new InvalidOperationException("The database encryption provider is unavailable.");
            }
            cmd.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA temp_store=MEMORY; PRAGMA busy_timeout=2000;";
            if (mode != SqliteOpenMode.ReadOnly)
                cmd.CommandText += " PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA locking_mode=NORMAL;";
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    private Workspace(string path, string? password, bool readOnly)
    {
        FilePath = Path.GetFullPath(path);
        passphrase = password;
        IsReadOnly = readOnly;
        if (!readOnly)
        {
            if (!File.Exists(FilePath)) throw new FileNotFoundException("Workspace file not found.", FilePath);
            writeLease = AcquireWriterLease(FilePath);
        }
        try
        {
            db = ReadWorkspace(FilePath, password, readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite);
        }
        catch
        {
            writeLease?.Dispose();
            throw;
        }
        try
        {
            if (!readOnly)
            {
                BackUpOlderVersion();
                Schema.Apply(db, null);
            }
            using (var vcmd = Command("PRAGMA user_version"))
                SchemaVersion = Convert.ToInt64(vcmd.ExecuteScalar());
            db.CreateFunction<string,string,bool>("matches", (text, term) =>
                text.Contains(term, StringComparison.CurrentCultureIgnoreCase));
            using var cmd = Command("SELECT id,name,active_world FROM workspace WHERE singleton=1");
            using var row = cmd.ExecuteReader();
            if (!row.Read()) throw new InvalidDataException();
            Id = Guid.Parse(row.GetString(0));
            Name = row.GetString(1);
            Space=row.GetString(2);
        }
        catch { db.Dispose(); writeLease?.Dispose(); throw; }
    }

    public static Workspace Open(string path, string? password = null) => new(path, password, false);

    public static Workspace OpenReadOnly(string path, string? password = null) => new(path, password, true);

    private void BackUpOlderVersion()
    {
        using var cmd=Command("PRAGMA application_id");
        if (Convert.ToInt64(cmd.ExecuteScalar())!=Schema.ApplicationId) return;
        cmd.CommandText="PRAGMA user_version";
        var version=Convert.ToInt64(cmd.ExecuteScalar());
        if (version<1 || version>=Schema.Migrations.Length) return;
        var directory=Path.GetDirectoryName(FilePath)!;
        var stem=Path.GetFileNameWithoutExtension(FilePath);
        var copy=Path.Combine(directory,$"{stem}.v{version}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}.atrament");
        Backup(copy);
    }

    public static Workspace Create(string path, string name, string? password = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (password != null) ValidateNewPassword(password);
        WriteNew(path, connection => Schema.Apply(connection, name), password);
        return Open(path, password);
    }

    private static void WriteNew(string path, Action<SqliteConnection> writer, string? password = null)
    {
        WriteStaged(path, temp =>
        {
            using var connection = Connect(temp, password);
            writer(connection);
            FlushStagedWal(connection);
        }, password);
    }

    public void Backup(string path)
    {
        if (passphrase is string password) CopyEncrypted(db, path, password, renewId: false);
        else WriteNew(path, dest => db.BackupDatabase(dest));
    }

    public void EncryptCopy(string path, string password)
    {
        ValidateNewPassword(password);
        CopyEncrypted(db, path, password, renewId: true);
    }

    public void ExportWithPassword(string path, string? newPassword)
    {
        if (newPassword != null)
        {
            ValidateNewPassword(newPassword);
            CopyEncrypted(db, path, newPassword, renewId: false);
        }
        else if (passphrase is string currentPassword)
        {
            CopyDecrypted(db, path, currentPassword);
        }
        else
        {
            WriteNew(path, dest => db.BackupDatabase(dest));
        }
    }

    private string BackupFolder => Path.Combine(Path.GetDirectoryName(FilePath)!, ".backups", Id.ToString("N"));
    private string BackupPrefix => Path.GetFileNameWithoutExtension(FilePath) + "-";

    public string[] BackupHistory()
    {
        if (!Directory.Exists(BackupFolder)) return [];
        var prefix = BackupPrefix;
        return Directory.EnumerateFiles(BackupFolder, "*.atrament")
            .Where(file => {
                var stem = Path.GetFileNameWithoutExtension(file);
                return stem.StartsWith(prefix, StringComparison.Ordinal) &&
                    DateTime.TryParseExact(stem[prefix.Length..], "yyyyMMdd-HHmmss-fffffff",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _);
            })
            .OrderByDescending(file => Path.GetFileName(file), StringComparer.Ordinal).ToArray();
    }

    public string RollingBackup(int keepCount = 5)
    {
        keepCount = Math.Clamp(keepCount, 1, 50);
        Directory.CreateDirectory(BackupFolder);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", System.Globalization.CultureInfo.InvariantCulture);
        var dest = Path.Combine(BackupFolder, BackupPrefix + stamp + ".atrament");
        Backup(dest);
        foreach (var stale in BackupHistory().Where(p => p != dest).Skip(keepCount - 1))
            try { File.Delete(stale); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return dest;
    }

    public Workspace OpenImportedCopy(string destination)
    {
        ImportCopy(db, destination, passphrase);
        return Open(destination, passphrase);
    }

    public static void ImportCopy(string source, string destination, string? password = null)
    {
        using var connection = ReadWorkspace(source, password, SqliteOpenMode.ReadOnly);
        ImportCopy(connection, destination, password);
    }

    private static void ImportCopy(SqliteConnection source, string destination, string? password)
    {
        if (password != null) CopyEncrypted(source, destination, password, renewId: true);
        else WriteNew(destination, dest =>
        {
            source.BackupDatabase(dest);
            RenewCopy(dest);
        });
    }

    private static void RenewCopy(SqliteConnection dest)
    {
        Schema.Apply(dest, null);
        using var renew = dest.CreateCommand();
        renew.CommandText = "UPDATE workspace SET id=$newId";
        renew.Parameters.AddWithValue("$newId", Guid.NewGuid().ToString());
        renew.ExecuteNonQuery();
    }

    public void Rename(string name)
    {
        EnsureWritable();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var cmd = Command("UPDATE workspace SET name=$name", ("$name", name.Trim()));
        cmd.ExecuteNonQuery();
        Name = name.Trim();
    }

    private SqliteCommand Command(string sql, params (string Key, object Value)[] values)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (key, value) in values) cmd.Parameters.AddWithValue(key, value);
        return cmd;
    }

    public void Dispose()
    {
        try
        {
            if (!IsReadOnly && db.State == System.Data.ConnectionState.Open)
            {
                using var ck = db.CreateCommand();
                ck.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
                ck.ExecuteNonQuery();
            }
        }
        catch { }
        db.Dispose();
        writeLease?.Dispose();
        passphrase = null;
    }
}
