using System.Security.Cryptography;

namespace Atrament.Core;

public sealed record CompactionResult(int RemovedAssets, long ReclaimedBytes);

public sealed partial class Workspace
{
    public const int MaxAssetBytes=128*1024*1024;
    public Page Attach(Page page,string name,byte[] bytes)
    {
        EnsureWritable();
        if (page.Trashed || bytes.Length>MaxAssetBytes || string.IsNullOrWhiteSpace(name))
            throw new InvalidDataException("Invalid attachment");
        var key=Convert.ToHexString(SHA256.HashData(bytes));
        var block=new Block(Guid.NewGuid(),BlockTypes.File,name,Asset:key);
        return Save(page with { Blocks=[..page.Blocks,block] },bytes);
    }

    public byte[] ReadAsset(Block block)
    {
        if (block.Asset==null) throw new InvalidDataException("Missing attachment ID");
        using var cmd=Command("SELECT data FROM assets WHERE hash=$hash AND length(data)<=$limit",
            ("$hash", block.Asset),("$limit",MaxAssetBytes));
        if (cmd.ExecuteScalar() is not byte[] bytes || Convert.ToHexString(SHA256.HashData(bytes))!=block.Asset)
            throw new InvalidDataException("Missing or damaged attachment");
        return bytes;
    }

    public void IndexAssetText(string hash, string content)
    {
        EnsureWritable();
        if (string.IsNullOrWhiteSpace(hash) || hash.Length != 64) throw new InvalidDataException("Invalid asset hash");
        using var tx = db.BeginTransaction();
        using var check = Command("SELECT 1 FROM assets WHERE hash=$hash", ("$hash", hash));
        check.Transaction = tx;
        if (check.ExecuteScalar() == null) throw new InvalidDataException("Unknown asset");
        using var upsert = Command("INSERT INTO asset_text(hash,content) VALUES($h,$c) ON CONFLICT(hash) DO UPDATE SET content=$c",
            ("$h", hash), ("$c", content ?? ""));
        upsert.Transaction = tx;
        upsert.ExecuteNonQuery();
        var affected = new List<(Guid PageId, string World)>();
        using (var find = Command("SELECT DISTINCT b.page, p.space FROM blocks b JOIN pages p ON p.id=b.page WHERE b.asset=$h", ("$h", hash)))
        {
            find.Transaction = tx;
            using var r = find.ExecuteReader();
            while (r.Read()) affected.Add((Guid.Parse(r.GetString(0)), r.GetString(1)));
        }
        foreach (var (pid, space) in affected)
            RefreshSearchRow(pid, space, tx);
        tx.Commit();
    }

    public string? ReadAssetText(string hash)
    {
        if (SchemaVersion < 13) return null;
        using var cmd = Command("SELECT content FROM asset_text WHERE hash=$h", ("$h", hash));
        return cmd.ExecuteScalar() as string;
    }

    public CompactionResult CompactAssets()
    {
        EnsureWritable();
        int removed = 0;
        long bytes = 0;
        using (var tx = db.BeginTransaction())
        {
            var candidates = new List<(string Hash, long Size)>();
            using (var cmd = Command("""
                SELECT a.hash, length(a.data) FROM assets a
                WHERE NOT EXISTS(SELECT 1 FROM blocks b WHERE b.asset=a.hash)
                """))
            {
                cmd.Transaction = tx;
                using var r = cmd.ExecuteReader();
                while (r.Read()) candidates.Add((r.GetString(0), r.GetInt64(1)));
            }
            if (candidates.Count > 0)
            {
                var snapshots = new List<string>();
                using (var rev = Command("SELECT snapshot FROM revisions"))
                {
                    rev.Transaction = tx;
                    using var r = rev.ExecuteReader();
                    while (r.Read()) snapshots.Add(r.GetString(0));
                }
                foreach (var (hash, size) in candidates)
                {
                    if (snapshots.Any(s => s.Contains(hash, StringComparison.Ordinal))) continue;
                    using var del = Command("DELETE FROM assets WHERE hash=$h", ("$h", hash));
                    del.Transaction = tx;
                    if (del.ExecuteNonQuery() == 1) { removed++; bytes += size; }
                }
            }
            tx.Commit();
        }
        using var vac = Command("VACUUM");
        vac.ExecuteNonQuery();
        return new(removed, bytes);
    }
}
