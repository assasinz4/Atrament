using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed class WorkspaceUnlockException : IOException
{
    internal WorkspaceUnlockException(Exception inner)
        : base("The workspace could not be read. It may be encrypted, the password may be incorrect, or the file may be damaged.", inner) { }
}

public sealed partial class Workspace
{
    // These settings are part of the encrypted workspace format.
    private const int PasswordIterations = 600_000;

    public static void ValidateNewPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.EnumerateRunes().Count() < 12 || password.Length > 1024)
            throw new ArgumentException("Use a password of at least 12 characters and at most 1024 UTF-16 code units.");
    }

    private static string PasswordHex(string password)
    {
        // The prefix keeps SQLite3MC from interpreting a password as a raw key.
        byte[] bytes = Encoding.UTF8.GetBytes("Atrament:" + password);
        try { return Convert.ToHexString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private static SqliteConnection ReadWorkspace(string path, string? password, SqliteOpenMode mode)
    {
        SqliteConnection? connection = null;
        try
        {
            connection = Connect(path, password, mode);
            using var check = connection.CreateCommand();
            check.CommandText = "PRAGMA application_id";
            if (Convert.ToInt64(check.ExecuteScalar()) != Schema.ApplicationId)
                throw new InvalidDataException("Not an Atrament workspace.");
            check.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt64(check.ExecuteScalar());
            if (version < 1 || version > Schema.Migrations.Length)
                throw new InvalidDataException("Unsupported schema.");
            return connection;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == SQLitePCL.raw.SQLITE_NOTADB)
        {
            connection?.Dispose();
            throw new WorkspaceUnlockException(error);
        }
        catch
        {
            connection?.Dispose();
            throw;
        }
    }

    private static void CopyDecrypted(SqliteConnection source, string path, string currentPassword)
    {
        WriteStaged(path, temp =>
        {
            using (var copy = source.CreateCommand())
            {
                copy.CommandText = "VACUUM main INTO $destination";
                copy.Parameters.AddWithValue("$destination",
                    new Uri(temp).AbsoluteUri + $"?cipher=chacha20&legacy=0&kdf_iter={PasswordIterations}&hexkey={PasswordHex(currentPassword)}");
                copy.ExecuteNonQuery();
            }
            using (var dest = ReadWorkspace(temp, currentPassword, SqliteOpenMode.ReadWrite))
            {
                using var rekey = dest.CreateCommand();
                rekey.CommandText = "PRAGMA rekey='';";
                rekey.ExecuteNonQuery();
                FlushStagedWal(dest);
            }
            Span<byte> header = stackalloc byte[16];
            using (var f = File.OpenRead(temp)) f.ReadExactly(header);
            if (!header.SequenceEqual("SQLite format 3\0"u8))
                throw new InvalidDataException("The database provider failed to write a decrypted copy.");
        }, password: null);
    }

    private static void CopyEncrypted(SqliteConnection source, string path, string password, bool renewId)
    {
        WriteStaged(path, temp =>
        {
            // SQLite3MC configures the destination before SQLite writes its first page.
            using var copy = source.CreateCommand();
            copy.CommandText = "VACUUM main INTO $destination";
            copy.Parameters.AddWithValue("$destination",
                new Uri(temp).AbsoluteUri + $"?cipher=chacha20&legacy=0&kdf_iter={PasswordIterations}&hexkey={PasswordHex(password)}");
            try { copy.ExecuteNonQuery(); }
            catch (SqliteException error)
            {
                // The native error can include the destination URI containing the password.
                throw new IOException($"The encrypted copy could not be written (SQLite {error.SqliteExtendedErrorCode}).");
            }
            if (renewId)
            {
                using var dest = ReadWorkspace(temp, password, SqliteOpenMode.ReadWrite);
                RenewCopy(dest);
                FlushStagedWal(dest);
            }
        }, password);
    }

    private static void FlushStagedWal(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE); PRAGMA journal_mode=DELETE;";
        cmd.ExecuteNonQuery();
    }

    private static void WriteStaged(string path, Action<string> write, string? password)
    {
        path = Path.GetFullPath(path);
        if (File.Exists(path)) throw new IOException("The destination already exists.");
        var temp = Path.Combine(Path.GetDirectoryName(path)!, Guid.NewGuid().ToString("N") + ".tmp");
        using (File.Open(temp, FileMode.CreateNew)) { }
        try
        {
            write(temp);
            if (password != null)
            {
                Span<byte> header = stackalloc byte[16];
                using (var file = File.OpenRead(temp)) file.ReadExactly(header);
                if (header.SequenceEqual("SQLite format 3\0"u8))
                    throw new InvalidDataException("The database provider wrote an unencrypted workspace.");

                using var verified = ReadWorkspace(temp, password, SqliteOpenMode.ReadOnly);
                using var check = verified.CreateCommand();
                check.CommandText = "PRAGMA quick_check";
                if (!Equals(check.ExecuteScalar(), "ok"))
                    throw new InvalidDataException("The encrypted copy did not pass the database integrity check.");
            }
            // VACUUM INTO does not itself guarantee an fsync of the output.
            using (var file = File.Open(temp, FileMode.Open, FileAccess.ReadWrite)) file.Flush(flushToDisk: true);
            File.Move(temp, path, overwrite: false);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (File.Exists(temp + "-wal")) File.Delete(temp + "-wal");
            if (File.Exists(temp + "-shm")) File.Delete(temp + "-shm");
        }
    }
}

