using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record AppRecord(Guid Owner, string App, string Kind, int SchemaVersion, string Payload, DateTime Updated);

public sealed partial class Workspace
{
    private static readonly Regex AppKeyPattern = new(@"^[a-z][a-z0-9._-]{0,63}$", RegexOptions.NonBacktracking);

    private static void ValidateAppKey(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || !AppKeyPattern.IsMatch(value))
            throw new InvalidDataException($"Invalid {label}: {value}");
    }

    public AppRecord SetAppData(Guid ownerPage, string app, string kind, int schemaVersion, string payloadJson)
    {
        EnsureWritable();
        using var tx = db.BeginTransaction();
        var record = WriteAppData(ownerPage, app, kind, schemaVersion, payloadJson, Space, tx);
        tx.Commit();
        return record;
    }

    internal AppRecord WriteAppData(Guid ownerPage, string app, string kind, int schemaVersion, string payloadJson, string space, SqliteTransaction tx)
    {
        ValidateAppKey(app, "app");
        ValidateAppKey(kind, "kind");
        if (schemaVersion < 1) throw new InvalidDataException("Schema version must be >= 1");
        using (var parsed = JsonDocument.Parse(payloadJson))
            payloadJson = parsed.RootElement.GetRawText();

        using var check = Command("SELECT space FROM pages WHERE id=$id", ("$id", ownerPage.ToString()));
        check.Transaction = tx;
        var ownerSpace = check.ExecuteScalar() as string;
        if (ownerSpace == null || ownerSpace != space)
            throw new InvalidDataException("App data target page not found in active world.");

        var now = DateTime.UtcNow;
        using var cmd = Command("""
            INSERT INTO app_data(owner,app,kind,schema_version,payload,updated)
            VALUES($owner,$app,$kind,$ver,$payload,$updated)
            ON CONFLICT(owner,app,kind) DO UPDATE SET schema_version=$ver,payload=$payload,updated=$updated
            """, ("$owner", ownerPage.ToString()), ("$app", app), ("$kind", kind),
            ("$ver", schemaVersion), ("$payload", payloadJson), ("$updated", now.ToString("O")));
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
        return new(ownerPage, app, kind, schemaVersion, payloadJson, now);
    }

    public List<AppRecord> GetAppData(Guid ownerPage, string? app = null)
    {
        if (SchemaVersion < 13) return [];
        var resolved = ResolveId(ownerPage);
        using var cmd = Command("""
            SELECT a.owner,a.app,a.kind,a.schema_version,a.payload,a.updated
            FROM app_data a JOIN pages p ON p.id=a.owner
            WHERE a.owner=$owner AND p.space=$space AND ($app IS NULL OR a.app=$app)
            ORDER BY a.app,a.kind
            """, ("$owner", resolved.ToString()), ("$space", Space), ("$app", (object?)app ?? DBNull.Value));
        using var r = cmd.ExecuteReader();
        var list = new List<AppRecord>();
        while (r.Read())
            list.Add(new(Guid.Parse(r.GetString(0)), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4),
                DateTime.Parse(r.GetString(5), null, System.Globalization.DateTimeStyles.RoundtripKind)));
        return list;
    }

    public List<AppRecord> QueryAppData(string app, string? kind = null, bool allWorlds = false)
    {
        if (SchemaVersion < 13) return [];
        ValidateAppKey(app, "app");
        if (kind != null) ValidateAppKey(kind, "kind");
        using var cmd = Command("""
            SELECT a.owner,a.app,a.kind,a.schema_version,a.payload,a.updated
            FROM app_data a JOIN pages p ON p.id=a.owner
            WHERE a.app=$app AND ($kind IS NULL OR a.kind=$kind) AND ($all OR p.space=$space) AND p.trashed=0
            ORDER BY a.updated DESC, a.owner
            """, ("$app", app), ("$kind", (object?)kind ?? DBNull.Value), ("$all", allWorlds), ("$space", Space));
        using var r = cmd.ExecuteReader();
        var list = new List<AppRecord>();
        while (r.Read())
            list.Add(new(Guid.Parse(r.GetString(0)), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4),
                DateTime.Parse(r.GetString(5), null, System.Globalization.DateTimeStyles.RoundtripKind)));
        return list;
    }

    public bool RemoveAppData(Guid ownerPage, string app, string kind)
    {
        EnsureWritable();
        ValidateAppKey(app, "app");
        ValidateAppKey(kind, "kind");
        using var cmd = Command("DELETE FROM app_data WHERE owner=$owner AND app=$app AND kind=$kind",
            ("$owner", ownerPage.ToString()), ("$app", app), ("$kind", kind));
        return cmd.ExecuteNonQuery() > 0;
    }
}
