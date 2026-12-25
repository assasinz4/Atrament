using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record ParsedMarkdown(Details? Frontmatter, List<Block> Blocks, List<string> RawWikiTargets);

public sealed record MarkdownExportSummary(int PageCount, int LinkCount, int AnnotationCount, string OutputPath);

public sealed record SereinPatch(
    string Format,
    Guid? WorkspaceId,
    string? Space,
    PatchOperation[] Operations);

public sealed record PatchOperation(
    string Op,
    Guid? PageId = null,
    long? BaseRevision = null,
    string? Title = null,
    Guid? Parent = null,
    bool? Folder = null,
    string? BlockKind = null,
    string? BlockText = null,
    string? FactName = null,
    string? FactValue = null,
    string? FactType = null,
    long? Since = null,
    long? Until = null,
    string? Source = null,
    string? Perspective = null,
    string? App = null,
    string? AppKind = null,
    int? AppSchemaVersion = null,
    JsonElement? AppPayload = null);

public sealed record PatchPreview(int OperationCount, List<string> Descriptions, List<string> Conflicts)
{
    public bool CanApply => Conflicts.Count == 0 && OperationCount > 0;
}

public static class HubInterchange
{
    private static readonly Regex WikiLinkPattern = new(@"\[\[([^\[\]\|#]+?)(?:#[^\[\]\|]*)?(?:\|([^\[\]]+))?\]\]", RegexOptions.NonBacktracking);

    public static ParsedMarkdown ParseMarkdownWithFrontmatter(string source)
    {
        var normalized = source.ReplaceLineEndings("\n");
        Details? details = null;
        string body = normalized;

        if (normalized.StartsWith("---\n", StringComparison.Ordinal))
        {
            int close = normalized.IndexOf("\n---\n", 4, StringComparison.Ordinal);
            if (close < 0 && normalized.EndsWith("\n---", StringComparison.Ordinal))
                close = normalized.Length - 4;
            if (close > 3)
            {
                var yaml = normalized[4..close];
                body = close + 5 <= normalized.Length ? normalized[(close + 5)..] : "";
                details = ParseSimpleYaml(yaml);
            }
        }

        var blocks = MarkdownDocument.Parse(body);
        var wikiTargets = new List<string>();
        foreach (var b in blocks)
        {
            foreach (Match m in WikiLinkPattern.Matches(b.Text))
            {
                var target = m.Groups[1].Value.Trim();
                if (target.Length > 0) wikiTargets.Add(target);
            }
        }
        return new(details, blocks, wikiTargets);
    }

    private static Details? ParseSimpleYaml(string yaml)
    {
        string kind = "", aliases = "", categories = "", canon = "";
        var facts = new List<Fact>();
        string? listKey = null;
        var listItems = new List<string>();

        void FlushList()
        {
            if (listKey == null || listItems.Count == 0) { listKey = null; listItems.Clear(); return; }
            var joined = string.Join(", ", listItems);
            switch (listKey)
            {
                case "aliases" or "alias": aliases = string.IsNullOrEmpty(aliases) ? joined : aliases + ", " + joined; break;
                case "tags" or "categories" or "category": categories = string.IsNullOrEmpty(categories) ? joined : categories + ", " + joined; break;
                default:
                    if (listKey is not ("id" or "world" or "title" or "created" or "updated"))
                        facts.Add(new(Guid.NewGuid(), listKey, joined, FieldType.Text));
                    break;
            }
            listKey = null;
            listItems.Clear();
        }

        foreach (var rawLine in yaml.Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            if (listKey != null && (line.StartsWith("  -") || line.StartsWith("\t-") || line.TrimStart().StartsWith("- ")))
            {
                var item = line.TrimStart().TrimStart('-').Trim().Trim('"', '\'');
                if (item.Length > 0) listItems.Add(item);
                continue;
            }
            FlushList();
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var key = line[..colon].Trim().ToLowerInvariant();
            var val = line[(colon + 1)..].Trim();
            if (val.Length == 0) { listKey = key; continue; }
            if (val.StartsWith('[') && val.EndsWith(']'))
            {
                var inner = val[1..^1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim('"', '\'')).Where(x => x.Length > 0).ToArray();
                val = string.Join(", ", inner);
            }
            else val = val.Trim('"', '\'');
            if (val.Length == 0) continue;

            switch (key)
            {
                case "kind" or "type": kind = val; break;
                case "aliases" or "alias": aliases = val; break;
                case "tags" or "categories" or "category": categories = val; break;
                case "canon" or "status": canon = val; break;
                case "id" or "world" or "title" or "created" or "updated": break;
                default:
                    var fType = long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ? FieldType.Integer
                        : decimal.TryParse(val, NumberStyles.Number, CultureInfo.InvariantCulture, out _) ? FieldType.Decimal
                        : val.Equals("true", StringComparison.OrdinalIgnoreCase) || val.Equals("false", StringComparison.OrdinalIgnoreCase) ? FieldType.Boolean
                        : FieldType.Text;
                    facts.Add(new(Guid.NewGuid(), line[..colon].Trim(), fType == FieldType.Boolean ? val.ToLowerInvariant() : val, fType));
                    break;
            }
        }
        FlushList();
        if (kind.Length == 0 && aliases.Length == 0 && categories.Length == 0 && canon.Length == 0 && facts.Count == 0)
            return null;
        return Details.Empty with { Kind = kind, Aliases = aliases, Categories = categories, Canon = canon, Facts = facts.ToArray() };
    }

    public static Block ResolveWikiLinks(Block block, IReadOnlyDictionary<string, Guid> titleToId, Guid selfId)
    {
        if (!DocumentCommands.Convertible(block) || !block.Text.Contains("[[", StringComparison.Ordinal))
            return block;
        var matches = WikiLinkPattern.Matches(block.Text);
        if (matches.Count == 0) return block;

        var current = block;
        // Process from right to left so earlier offsets remain stable.
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            var m = matches[i];
            var rawTarget = m.Groups[1].Value.Trim();
            var display = m.Groups[2].Success && !string.IsNullOrWhiteSpace(m.Groups[2].Value) ? m.Groups[2].Value.Trim() : rawTarget;
            var lookup = rawTarget.Contains('/') ? rawTarget[(rawTarget.LastIndexOf('/') + 1)..] : rawTarget;
            if (!titleToId.TryGetValue(rawTarget, out var destId) && !titleToId.TryGetValue(lookup, out destId))
                continue;
            if (destId == selfId) continue;
            var replaced = current.Text[..m.Index] + display + current.Text[(m.Index + m.Length)..];
            current = current.Edit(replaced).Mark(m.Index, m.Index + display.Length, destId);
        }
        return current;
    }

    public static string SafeFileName(string title, Guid id)
    {
        var name = string.IsNullOrWhiteSpace(title) ? "Untitled-" + id.ToString("N")[..8] : title.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name) sb.Append(Array.IndexOf(invalid, ch) >= 0 || ch is '/' or '\\' ? '_' : ch);
        var clean = sb.ToString().Trim().TrimEnd('.');
        return clean.Length == 0 ? "Untitled-" + id.ToString("N")[..8] : clean.Length > 96 ? clean[..96].Trim() : clean;
    }
}

public sealed partial class Workspace
{
    public MarkdownExportSummary ExportMarkdownVault(string destinationPath, IEnumerable<Guid>? pageIds = null, bool singleBundle = false)
    {
        var allInfos = List();
        var infoMap = allInfos.ToDictionary(x => x.Id);
        var selectedIds = pageIds == null ? allInfos.Select(x => x.Id).ToList() : pageIds.Where(infoMap.ContainsKey).Distinct().ToList();
        if (selectedIds.Count == 0) throw new InvalidOperationException("No active pages to export.");

        var pages = selectedIds.Select(Load).ToList();
        var titleById = allInfos.ToDictionary(x => x.Id, x => string.IsNullOrWhiteSpace(x.Title) ? x.Id.ToString("N")[..8] : x.Title);
        int linkCount = 0, annotationCount = 0;

        string RenderPage(Page p)
        {
            var sb = new StringBuilder();
            var info = p.Info;
            sb.AppendLine("---");
            sb.AppendLine($"id: \"{p.Id}\"");
            sb.AppendLine($"world: \"{Space}\"");
            sb.AppendLine($"title: \"{p.Title.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"");
            if (info.Kind.Length > 0) sb.AppendLine($"kind: \"{info.Kind.Replace("\"", "\\\"")}\"");
            if (info.Aliases.Length > 0) sb.AppendLine($"aliases: \"{info.Aliases.Replace("\"", "\\\"")}\"");
            if (info.Categories.Length > 0) sb.AppendLine($"categories: \"{info.Categories.Replace("\"", "\\\"")}\"");
            if (info.Canon.Length > 0) sb.AppendLine($"canon: \"{info.Canon.Replace("\"", "\\\"")}\"");
            foreach (var f in info.Facts.Where(x => x.Target == null && x.Binding?.Unset != true))
            {
                var key = f.Name.Replace(":", "-").Trim();
                if (key.Length > 0 && key is not ("id" or "world" or "title" or "kind" or "aliases" or "categories" or "canon"))
                    sb.AppendLine($"{key}: \"{f.Value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"");
            }
            sb.AppendLine("---");
            sb.AppendLine();

            foreach (var b in p.Blocks.Where(x => x.Kind != BlockTypes.Query))
            {
                if (BlockTypes.IsCustom(b.Kind))
                {
                    sb.AppendLine($"```{b.Kind}");
                    sb.AppendLine(b.Text);
                    sb.AppendLine("```");
                    sb.AppendLine();
                    continue;
                }
                if (b.Kind == BlockTypes.File)
                {
                    sb.AppendLine($"> 📎 Ek / Attachment: `{b.Text}`");
                    var marks = Marks(b.Id);
                    if (marks.Count > 0)
                    {
                        annotationCount += marks.Count;
                        sb.AppendLine();
                        sb.AppendLine($"#### PDF Notları · {b.Text}");
                        foreach (var m in marks)
                        {
                            sb.Append($"- **s.{m.Number} ({m.Kind})**: ");
                            if (m.Quote.Length > 0) sb.Append($"\"{m.Quote.ReplaceLineEndings(" ")}\" ");
                            if (m.Note.Length > 0) sb.Append($"— {m.Note.ReplaceLineEndings(" ")}");
                            sb.AppendLine();
                        }
                    }
                    sb.AppendLine();
                    continue;
                }
                if (b.Kind == BlockTypes.Reference && b.References.Count == 1)
                {
                    var dest = titleById.GetValueOrDefault(b.References[0].Target, b.References[0].Target.ToString("N")[..8]);
                    linkCount++;
                    sb.AppendLine($"> ![[{dest}]]");
                    sb.AppendLine();
                    continue;
                }
                if (b.References.Count > 0 && DocumentCommands.Convertible(b))
                {
                    var line = b.Text;
                    foreach (var lnk in b.References.OrderByDescending(l => l.Start))
                    {
                        var dest = titleById.GetValueOrDefault(lnk.Target, lnk.Target.ToString("N")[..8]);
                        var label = line.Substring(lnk.Start, lnk.Length);
                        var wiki = label.Equals(dest, StringComparison.OrdinalIgnoreCase) ? $"[[{dest}]]" : $"[[{dest}|{label}]]";
                        line = line[..lnk.Start] + wiki + line[lnk.End..];
                        linkCount++;
                    }
                    var prefix = b.Kind switch
                    {
                        BlockTypes.Heading => new string('#', Math.Clamp(b.Layout?.Level ?? 1, 1, 6)) + " ",
                        BlockTypes.Quote => "> ",
                        BlockTypes.Task => b.Done ? "- [x] " : "- [ ] ",
                        _ => b.Layout?.Marker is { Length: > 0 } m ? m + " " : ""
                    };
                    sb.AppendLine(prefix + line);
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine(MarkdownDocument.Source(b));
                    sb.AppendLine();
                }
            }

            var rels = info.Facts.Where(f => f.Target is Guid tid && titleById.ContainsKey(tid)).ToList();
            if (rels.Count > 0)
            {
                sb.AppendLine("## İlişkiler / Relationships");
                foreach (var rel in rels)
                {
                    linkCount++;
                    sb.AppendLine($"- **{rel.Name}**: [[{titleById[rel.Target!.Value]}]]");
                }
                sb.AppendLine();
            }

            var appRecords = GetAppData(p.Id);
            if (appRecords.Count > 0)
            {
                sb.AppendLine("## Project Serein Verileri");
                foreach (var rec in appRecords)
                {
                    sb.AppendLine($"```{rec.App}.{rec.Kind}");
                    sb.AppendLine(rec.Payload);
                    sb.AppendLine("```");
                }
                sb.AppendLine();
            }
            return sb.ToString().TrimEnd() + "\n";
        }

        if (singleBundle)
        {
            var bundlePath = Path.GetFullPath(destinationPath);
            if (!bundlePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) bundlePath += ".md";
            Directory.CreateDirectory(Path.GetDirectoryName(bundlePath)!);
            var combined = new StringBuilder();
            combined.AppendLine($"# {Name} · Context Bundle");
            combined.AppendLine($"_Exported from Atrament ({pages.Count} pages, world: {Space})_");
            combined.AppendLine();
            foreach (var p in pages)
            {
                combined.AppendLine($"# {(string.IsNullOrWhiteSpace(p.Title) ? p.Id.ToString("N")[..8] : p.Title)}");
                combined.AppendLine();
                combined.AppendLine(RenderPage(p));
                combined.AppendLine("---");
                combined.AppendLine();
            }
            var tmp = bundlePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, combined.ToString(), new UTF8Encoding(false));
                File.Move(tmp, bundlePath, true);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
            return new(pages.Count, linkCount, annotationCount, bundlePath);
        }

        var rootDir = Path.GetFullPath(destinationPath);
        Directory.CreateDirectory(rootDir);
        var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string DirFor(Guid? parentId)
        {
            var segments = new Stack<string>();
            var seen = new HashSet<Guid>();
            var cur = parentId;
            while (cur is Guid pid && seen.Add(pid) && infoMap.TryGetValue(pid, out var pinfo))
            {
                segments.Push(HubInterchange.SafeFileName(pinfo.Title, pinfo.Id));
                cur = pinfo.Parent;
            }
            var dir = rootDir;
            while (segments.Count > 0) dir = Path.Combine(dir, segments.Pop());
            return dir;
        }

        foreach (var p in pages)
        {
            var dir = DirFor(p.Parent);
            Directory.CreateDirectory(dir);
            var baseName = HubInterchange.SafeFileName(p.Title, p.Id);
            var filePath = Path.Combine(dir, baseName + ".md");
            for (int n = 2; !usedPaths.Add(filePath); n++)
                filePath = Path.Combine(dir, $"{baseName} ({n}).md");
            File.WriteAllText(filePath, RenderPage(p), new UTF8Encoding(false));
        }
        return new(pages.Count, linkCount, annotationCount, rootDir);
    }

    public List<PdfMark> Marks(Guid blockId)
    {
        using var cmd = Command("SELECT id,block,number,kind,x,y,width,height,note,quote FROM pdf_marks WHERE block=$b ORDER BY number,rowid",
            ("$b", blockId.ToString()));
        using var r = cmd.ExecuteReader();
        var list = new List<PdfMark>();
        while (r.Read())
            list.Add(new(Guid.Parse(r.GetString(0)), Guid.Parse(r.GetString(1)), r.GetInt32(2), r.GetString(3),
                r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.GetDouble(7), r.GetString(8), r.GetString(9)));
        return list;
    }

    public static Workspace ImportJson(string jsonPath, string destinationPath, string? password = null)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, Encoding.UTF8));
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != "Atrament")
            throw new InvalidDataException("Not an Atrament JSON export.");
        var schema = root.GetProperty("schema").GetInt32();
        if (schema < 1 || schema > Schema.Migrations.Length)
            throw new InvalidDataException($"Unsupported JSON schema version: {schema}");
        if (password != null) ValidateNewPassword(password);

        var tables = new[]
        {
            "workspace", "worlds", "pages", "assets", "asset_text", "blocks", "text_links",
            "details", "facts", "detail_history", "app_data", "scenarios", "overrides",
            "redirects", "block_redirects", "layouts", "revisions", "annotations", "pdf_marks", "pins"
        };

        WriteStaged(destinationPath, temp =>
        {
            using var conn = Connect(temp, password);
            using var setup = conn.CreateCommand();
            setup.CommandText = "PRAGMA foreign_keys=OFF;";
            setup.ExecuteNonQuery();
            try
            {
                using var tx = conn.BeginTransaction();
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                for (int i = 0; i < Schema.Migrations.Length; i++)
                {
                    cmd.CommandText = Schema.Migrations[i] + $"\nPRAGMA user_version={i + 1};";
                    cmd.ExecuteNonQuery();
                }
                cmd.CommandText = $"PRAGMA application_id={Schema.ApplicationId};";
                cmd.ExecuteNonQuery();
                // Clear default seeded world row so imported worlds restore cleanly.
                cmd.CommandText = "DELETE FROM worlds;";
                cmd.ExecuteNonQuery();

                foreach (var table in tables)
                {
                    if (!root.TryGetProperty(table, out var rows) || rows.ValueKind != JsonValueKind.Array)
                        continue;
                    var knownCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var pragma = conn.CreateCommand())
                    {
                        pragma.Transaction = tx;
                        pragma.CommandText = $"PRAGMA table_info({table})";
                        using var cr = pragma.ExecuteReader();
                        while (cr.Read()) knownCols.Add(cr.GetString(1));
                    }
                    foreach (var row in rows.EnumerateArray())
                    {
                        var cols = new List<string>();
                        var vals = new List<object>();
                        foreach (var prop in row.EnumerateObject())
                        {
                            if (!knownCols.Contains(prop.Name)) continue;
                            cols.Add(prop.Name);
                            vals.Add(ConvertJsonColumn(table, prop.Name, prop.Value));
                        }
                        if (cols.Count == 0) continue;
                        var paramNames = cols.Select((_, idx) => "$p" + idx).ToArray();
                        using var ins = conn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = $"INSERT INTO {table}({string.Join(",", cols)}) VALUES({string.Join(",", paramNames)})";
                        for (int idx = 0; idx < vals.Count; idx++)
                            ins.Parameters.AddWithValue(paramNames[idx], vals[idx]);
                        ins.ExecuteNonQuery();
                    }
                }
                // Give imported workspace a fresh session ID so it won't collide with the source.
                cmd.CommandText = "UPDATE workspace SET id=$newId";
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("$newId", Guid.NewGuid().ToString());
                cmd.ExecuteNonQuery();

                cmd.Parameters.Clear();
                cmd.CommandText = "SELECT count(*) FROM workspace";
                if ((long)cmd.ExecuteScalar()! != 1) throw new InvalidDataException("Invalid workspace table in JSON.");
                cmd.CommandText = "SELECT count(*) FROM pragma_foreign_key_check";
                if ((long)cmd.ExecuteScalar()! != 0) throw new InvalidDataException("Foreign key violation in imported JSON.");
                tx.Commit();
            }
            finally
            {
                setup.CommandText = "PRAGMA foreign_keys=ON;";
                setup.ExecuteNonQuery();
            }
            FlushStagedWal(conn);
        }, password);

        var opened = Open(destinationPath, password);
        opened.RebuildSearchIndex();
        return opened;
    }

    private static object ConvertJsonColumn(string table, string column, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null) return DBNull.Value;
        if (table == "assets" && column == "data" && value.ValueKind == JsonValueKind.String)
            return Convert.FromBase64String(value.GetString()!);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()!,
            JsonValueKind.Number when value.TryGetInt64(out var l) => l,
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.True => 1L,
            JsonValueKind.False => 0L,
            JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
            _ => throw new InvalidDataException($"Unsupported JSON value for {table}.{column}")
        };
    }

    public static SereinPatch ParsePatch(string json)
    {
        var patch = JsonSerializer.Deserialize<SereinPatch>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Empty patch.");
        if (!string.Equals(patch.Format, "SereinPatch/1", StringComparison.Ordinal))
            throw new InvalidDataException("Unsupported patch format. Expected SereinPatch/1.");
        if (patch.Operations == null || patch.Operations.Length == 0)
            throw new InvalidDataException("Patch contains no operations.");
        return patch;
    }

    public PatchPreview PreviewPatch(SereinPatch patch)
    {
        var descriptions = new List<string>();
        var conflicts = new List<string>();
        if (patch.WorkspaceId is Guid wid && wid != Id)
            conflicts.Add($"Workspace ID mismatch (patch: {wid}, current: {Id}).");
        var targetSpace = string.IsNullOrWhiteSpace(patch.Space) ? Space : patch.Space;
        if (!Worlds().Any(w => w.Id == targetSpace))
            conflicts.Add($"Target world not found: {targetSpace}");

        for (int i = 0; i < patch.Operations.Length; i++)
        {
            var op = patch.Operations[i];
            var tag = $"#{i + 1} [{op.Op}]";
            switch (op.Op.ToLowerInvariant())
            {
                case "upsertpage":
                    if (op.PageId is Guid pid && PageExists(pid, targetSpace))
                    {
                        var existing = ReadPage(pid, targetSpace);
                        if (existing.ReadOnly) conflicts.Add($"{tag} Page is locked or trashed: {existing.Title}");
                        else if (op.BaseRevision is long rev && existing.Revision != rev)
                            conflicts.Add($"{tag} Revision conflict on '{existing.Title}' (expected {rev}, actual {existing.Revision}).");
                        else descriptions.Add($"{tag} Update page '{op.Title ?? existing.Title}'");
                    }
                    else descriptions.Add($"{tag} Create page '{op.Title ?? "Untitled"}'");
                    break;
                case "appendblock":
                    if (op.PageId is not Guid abPid || !PageExists(abPid, targetSpace))
                        conflicts.Add($"{tag} Target page missing.");
                    else
                    {
                        var p = ReadPage(abPid, targetSpace);
                        if (p.ReadOnly) conflicts.Add($"{tag} Page is locked or trashed: {p.Title}");
                        else if (op.BaseRevision is long rev && p.Revision != rev)
                            conflicts.Add($"{tag} Revision conflict on '{p.Title}' (expected {rev}, actual {p.Revision}).");
                        else descriptions.Add($"{tag} Append {op.BlockKind ?? BlockTypes.Paragraph} block to '{p.Title}'");
                    }
                    break;
                case "upsertfact":
                    if (op.PageId is not Guid fPid || !PageExists(fPid, targetSpace))
                        conflicts.Add($"{tag} Target page missing.");
                    else if (string.IsNullOrWhiteSpace(op.FactName))
                        conflicts.Add($"{tag} FactName is required.");
                    else
                    {
                        var p = ReadPage(fPid, targetSpace);
                        if (p.ReadOnly) conflicts.Add($"{tag} Page is locked or trashed: {p.Title}");
                        else if (op.BaseRevision is long rev && p.Revision != rev)
                            conflicts.Add($"{tag} Revision conflict on '{p.Title}' (expected {rev}, actual {p.Revision}).");
                        else descriptions.Add($"{tag} Upsert fact '{op.FactName}' = '{op.FactValue}' on '{p.Title}'");
                    }
                    break;
                case "setappdata":
                    if (op.PageId is not Guid aPid || !PageExists(aPid, targetSpace))
                        conflicts.Add($"{tag} Target page missing.");
                    else if (string.IsNullOrWhiteSpace(op.App) || string.IsNullOrWhiteSpace(op.AppKind) || op.AppPayload is null)
                        conflicts.Add($"{tag} App, AppKind and AppPayload are required.");
                    else descriptions.Add($"{tag} Set app_data {op.App}/{op.AppKind} on {aPid}");
                    break;
                default:
                    conflicts.Add($"{tag} Unknown operation '{op.Op}'.");
                    break;
            }
        }
        return new(patch.Operations.Length, descriptions, conflicts);
    }

    public int ApplyPatch(SereinPatch patch)
    {
        EnsureWritable();
        var preview = PreviewPatch(patch);
        if (!preview.CanApply)
            throw new InvalidOperationException("Patch cannot be applied: " + string.Join(" | ", preview.Conflicts));

        var targetSpace = string.IsNullOrWhiteSpace(patch.Space) ? Space : patch.Space;
        using var tx = db.BeginTransaction();
        int applied = 0;
        foreach (var op in patch.Operations)
        {
            switch (op.Op.ToLowerInvariant())
            {
                case "upsertpage":
                {
                    var pid = op.PageId ?? Guid.NewGuid();
                    Page target = PageExists(pid, targetSpace, tx)
                        ? ReadPage(pid, targetSpace, tx) with
                        {
                            Title = op.Title ?? ReadPage(pid, targetSpace, tx).Title,
                            Parent = op.Parent ?? ReadPage(pid, targetSpace, tx).Parent,
                            Folder = op.Folder ?? ReadPage(pid, targetSpace, tx).Folder
                        }
                        : new Page(pid, op.Title ?? "", 0, false, false,
                            [new Block(Guid.NewGuid(), op.BlockKind ?? BlockTypes.Paragraph, op.BlockText ?? "")],
                            op.Parent, Folder: op.Folder ?? false);
                    WritePage(target, null, tx, targetSpace);
                    applied++;
                    break;
                }
                case "appendblock":
                {
                    var p = ReadPage(op.PageId!.Value, targetSpace, tx);
                    var kind = string.IsNullOrWhiteSpace(op.BlockKind) ? BlockTypes.Paragraph : op.BlockKind;
                    var nb = new Block(Guid.NewGuid(), kind, op.BlockText ?? "");
                    WritePage(p with { Blocks = [.. p.Blocks, nb] }, null, tx, targetSpace);
                    applied++;
                    break;
                }
                case "upsertfact":
                {
                    var p = ReadPage(op.PageId!.Value, targetSpace, tx);
                    var fType = Enum.TryParse<FieldType>(op.FactType, true, out var parsedType) ? parsedType : FieldType.Text;
                    var existing = p.Info.Facts.Where(f => !f.Name.Equals(op.FactName, StringComparison.OrdinalIgnoreCase)).ToList();
                    existing.Add(new Fact(Guid.NewGuid(), op.FactName!.Trim(), op.FactValue ?? "", fType,
                        Since: op.Since, Until: op.Until, Source: op.Source ?? "", Perspective: op.Perspective ?? ""));
                    WritePage(p with { Data = p.Info with { Facts = existing.ToArray() } }, null, tx, targetSpace);
                    applied++;
                    break;
                }
                case "setappdata":
                {
                    WriteAppData(op.PageId!.Value, op.App!, op.AppKind!, op.AppSchemaVersion ?? 1,
                        op.AppPayload!.Value.GetRawText(), targetSpace, tx);
                    applied++;
                    break;
                }
            }
        }
        tx.Commit();
        return applied;
    }

    private bool PageExists(Guid id, string space, SqliteTransaction? tx = null)
    {
        using var cmd = Command("SELECT 1 FROM pages WHERE id=$id AND space=$space", ("$id", id.ToString()), ("$space", space));
        cmd.Transaction = tx;
        return cmd.ExecuteScalar() != null;
    }
}
