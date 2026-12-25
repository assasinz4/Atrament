using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record WorldSearchHit(string SpaceId, string SpaceName, PageInfo Page, string Snippet);

public sealed partial class Workspace
{
    private static readonly Regex FtsTokenPattern = new(@"[\p{L}\p{Nd}]{2,}", RegexOptions.NonBacktracking);

    private static string? BuildFtsQuery(string query)
    {
        var trimmed = query.Trim();
        if (trimmed.Length < 2) return null;
        var tokens = FtsTokenPattern.Matches(trimmed).Select(m => m.Value).Distinct().ToArray();
        if (tokens.Length == 0) return null;
        return string.Join(" AND ", tokens.Select(t => $"\"{t.Replace("\"", "")}\"*"));
    }

    public List<PageInfo> List(View view = View.Pages, string query = "")
    {
        if(SearchTerms.Advanced(query))return SearchTerms.Filter(this,view,query);
        var trimmed = query.Trim();
        bool hasV13 = SchemaVersion >= 13;
        if (hasV13 && trimmed.Length > 0 && BuildFtsQuery(trimmed) is string fts)
        {
            try
            {
                using var ftsCmd = Command("""
                    SELECT p.id,p.title,p.starred,p.parent,p.ordering,p.locked,p.folder FROM pages p
                    LEFT JOIN details d ON d.page=p.id
                    WHERE p.space=$world AND p.trashed=$trash AND (NOT $favorites OR p.starred)
                    AND (NOT $entities OR d.kind<>'')
                    AND (NOT $linked OR EXISTS(SELECT 1 FROM facts f WHERE f.target IS NOT NULL AND (f.owner=p.id OR f.target=p.id))
                        OR EXISTS(SELECT 1 FROM text_links l JOIN blocks b ON b.id=l.block WHERE l.target=p.id OR b.page=p.id))
                    AND (NOT $tasks OR EXISTS(SELECT 1 FROM blocks b WHERE b.page=p.id AND b.kind='task' AND b.done=0))
                    AND p.id IN (SELECT page_id FROM search_index WHERE space=$world AND search_index MATCH $fts)
                    ORDER BY p.modified DESC,p.id
                    """, ("$world", Space), ("$trash", view == View.Trash), ("$favorites", view == View.Favorites),
                         ("$entities", view == View.Entities), ("$linked", view == View.Linked),
                         ("$tasks", view == View.Tasks), ("$fts", fts));
                using var ftsRows = ftsCmd.ExecuteReader();
                var fast = new List<PageInfo>();
                while (ftsRows.Read()) fast.Add(new(Guid.Parse(ftsRows.GetString(0)), ftsRows.GetString(1), ftsRows.GetBoolean(2),
                    ftsRows.IsDBNull(3) ? null : Guid.Parse(ftsRows.GetString(3)), ftsRows.GetInt64(4), ftsRows.GetBoolean(5), ftsRows.GetBoolean(6)));
                if (fast.Count > 0) return fast;
            }
            catch (SqliteException) { }
        }
        var assetClause = hasV13 ? "OR EXISTS(SELECT 1 FROM blocks b JOIN asset_text at ON at.hash=b.asset WHERE b.page=p.id AND matches(at.content,$query))" : "";
        using var cmd = Command($"""
            SELECT p.id,p.title,p.starred,p.parent,p.ordering,p.locked,p.folder FROM pages p LEFT JOIN details d ON d.page=p.id
            WHERE p.space=$world AND p.trashed=$trash AND (NOT $favorites OR p.starred)
            AND (NOT $entities OR d.kind<>'')
            AND (NOT $linked OR EXISTS(SELECT 1 FROM facts f WHERE f.target IS NOT NULL AND (f.owner=p.id OR f.target=p.id))
                OR EXISTS(SELECT 1 FROM text_links l JOIN blocks b ON b.id=l.block WHERE l.target=p.id OR b.page=p.id))
            AND (NOT $tasks OR EXISTS(SELECT 1 FROM blocks b WHERE b.page=p.id AND b.kind='task' AND b.done=0))
            AND ($query='' OR matches(p.title,$query) OR
                (d.page IS NOT NULL AND (matches(d.aliases,$query) OR matches(d.categories,$query) OR matches(d.kind,$query) OR matches(d.canon,$query))) OR
                EXISTS(SELECT 1 FROM facts f WHERE f.owner=p.id AND
                (matches(f.name,$query) OR matches(f.value,$query) OR matches(f.source,$query) OR matches(f.perspective,$query) OR matches(f.canon,$query))) OR
                EXISTS(SELECT 1 FROM blocks b WHERE b.page=p.id AND b.kind<>'results' AND matches(b.content,$query)) {assetClause})
            ORDER BY p.modified DESC,p.id
            """, ("$world",Space),("$trash", view == View.Trash), ("$favorites", view == View.Favorites),
                 ("$entities",view==View.Entities),("$linked",view==View.Linked),("$tasks",view==View.Tasks),("$query", trimmed));
        using var rows = cmd.ExecuteReader();
        var items = new List<PageInfo>();
        while (rows.Read()) items.Add(new(Guid.Parse(rows.GetString(0)), rows.GetString(1), rows.GetBoolean(2),
            rows.IsDBNull(3) ? null : Guid.Parse(rows.GetString(3)),rows.GetInt64(4),rows.GetBoolean(5),rows.GetBoolean(6)));
        return items;
    }

    public List<WorldSearchHit> SearchAllWorlds(string query, bool includeTrash = false)
    {
        var trimmed = query.Trim();
        var results = new List<WorldSearchHit>();
        if (trimmed.Length == 0) return results;
        bool hasV13 = SchemaVersion >= 13;
        if (hasV13 && BuildFtsQuery(trimmed) is string fts)
        {
            try
            {
                using var cmd = Command("""
                    SELECT p.space, COALESCE(w.name,''), p.id, p.title, p.starred, p.parent, p.ordering, p.locked, p.folder,
                           snippet(search_index, -1, '[', ']', '…', 18)
                    FROM search_index
                    JOIN pages p ON p.id = search_index.page_id
                    LEFT JOIN worlds w ON w.id = p.space
                    WHERE search_index MATCH $fts AND ($trash OR p.trashed=0)
                    ORDER BY bm25(search_index), p.modified DESC
                    LIMIT 200
                    """, ("$fts", fts), ("$trash", includeTrash));
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var info = new PageInfo(Guid.Parse(r.GetString(2)), r.GetString(3), r.GetBoolean(4),
                        r.IsDBNull(5) ? null : Guid.Parse(r.GetString(5)), r.GetInt64(6), r.GetBoolean(7), r.GetBoolean(8));
                    results.Add(new(r.GetString(0), r.GetString(1), info, r.IsDBNull(9) ? "" : r.GetString(9)));
                }
                if (results.Count > 0) return results;
            }
            catch (SqliteException) { }
        }
        var assetClause = hasV13 ? "OR EXISTS(SELECT 1 FROM blocks b JOIN asset_text at ON at.hash=b.asset WHERE b.page=p.id AND matches(at.content,$q))" : "";
        using var fallback = Command($"""
            SELECT p.space, COALESCE(w.name,''), p.id, p.title, p.starred, p.parent, p.ordering, p.locked, p.folder
            FROM pages p LEFT JOIN worlds w ON w.id=p.space LEFT JOIN details d ON d.page=p.id
            WHERE ($trash OR p.trashed=0) AND (
                matches(p.title,$q) OR
                (d.page IS NOT NULL AND (matches(d.aliases,$q) OR matches(d.categories,$q) OR matches(d.kind,$q) OR matches(d.canon,$q))) OR
                EXISTS(SELECT 1 FROM facts f WHERE f.owner=p.id AND (matches(f.name,$q) OR matches(f.value,$q) OR matches(f.source,$q))) OR
                EXISTS(SELECT 1 FROM blocks b WHERE b.page=p.id AND b.kind<>'results' AND matches(b.content,$q)) {assetClause})
            ORDER BY p.modified DESC, p.id LIMIT 200
            """, ("$q", trimmed), ("$trash", includeTrash));
        using var rows = fallback.ExecuteReader();
        while (rows.Read())
        {
            var info = new PageInfo(Guid.Parse(rows.GetString(2)), rows.GetString(3), rows.GetBoolean(4),
                rows.IsDBNull(5) ? null : Guid.Parse(rows.GetString(5)), rows.GetInt64(6), rows.GetBoolean(7), rows.GetBoolean(8));
            results.Add(new(rows.GetString(0), rows.GetString(1), info, ""));
        }
        return results;
    }

    public void RebuildSearchIndex()
    {
        EnsureWritable();
        using var tx = db.BeginTransaction();
        using var clear = Command("DELETE FROM search_index");
        clear.Transaction = tx;
        clear.ExecuteNonQuery();
        using var fill = Command("""
            INSERT INTO search_index(page_id,space,title,body,metadata,asset_content)
            SELECT p.id, p.space, p.title,
                COALESCE((SELECT group_concat(b.content, char(10)) FROM blocks b WHERE b.page=p.id AND b.kind<>'results'), ''),
                TRIM(
                    COALESCE((SELECT d.kind || ' ' || d.aliases || ' ' || d.categories || ' ' || d.canon FROM details d WHERE d.page=p.id), '') || ' ' ||
                    COALESCE((SELECT group_concat(f.name || ' ' || f.value || ' ' || f.source || ' ' || f.perspective || ' ' || f.canon, ' ') FROM facts f WHERE f.owner=p.id), '')
                ),
                COALESCE((SELECT group_concat(at.content, char(10)) FROM blocks b JOIN asset_text at ON at.hash=b.asset WHERE b.page=p.id), '')
            FROM pages p
            """);
        fill.Transaction = tx;
        fill.ExecuteNonQuery();
        tx.Commit();
    }

    private void RefreshSearchRow(Guid pageId, string space, SqliteTransaction tx)
    {
        var pid = pageId.ToString();
        using var del = Command("DELETE FROM search_index WHERE page_id=$id", ("$id", pid));
        del.Transaction = tx;
        del.ExecuteNonQuery();
        using var ins = Command("""
            INSERT INTO search_index(page_id,space,title,body,metadata,asset_content)
            SELECT p.id, p.space, p.title,
                COALESCE((SELECT group_concat(b.content, char(10)) FROM blocks b WHERE b.page=p.id AND b.kind<>'results'), ''),
                TRIM(
                    COALESCE((SELECT d.kind || ' ' || d.aliases || ' ' || d.categories || ' ' || d.canon FROM details d WHERE d.page=p.id), '') || ' ' ||
                    COALESCE((SELECT group_concat(f.name || ' ' || f.value || ' ' || f.source || ' ' || f.perspective || ' ' || f.canon, ' ') FROM facts f WHERE f.owner=p.id), '')
                ),
                COALESCE((SELECT group_concat(at.content, char(10)) FROM blocks b JOIN asset_text at ON at.hash=b.asset WHERE b.page=p.id), '')
            FROM pages p WHERE p.id=$id AND p.space=$space
            """, ("$id", pid), ("$space", space));
        ins.Transaction = tx;
        ins.ExecuteNonQuery();
    }

    public Page Load(Guid id)=>ReadPage(id,Space);

    public Page LoadInWorld(Guid id, string space) => ReadPage(id, space);

    public void DeletePermanently(Guid pageId)
    {
        EnsureWritable();
        using var tx = db.BeginTransaction();
        PurgePage(pageId, tx);
        tx.Commit();
    }

    public int EmptyTrash()
    {
        EnsureWritable();
        var ids = List(View.Trash).Select(x => x.Id).ToList();
        if (ids.Count == 0) return 0;
        using var tx = db.BeginTransaction();
        foreach (var id in ids) PurgePage(id, tx);
        tx.Commit();
        return ids.Count;
    }

    private void PurgePage(Guid pageId, SqliteTransaction tx)
    {
        var pid = pageId.ToString();
        using var check = Command("SELECT trashed FROM pages WHERE id=$id AND space=$w", ("$id", pid), ("$w", Space));
        check.Transaction = tx;
        var val = check.ExecuteScalar();
        if (val == null || Convert.ToInt64(val) == 0)
            throw new InvalidOperationException("Move page to trash before permanent deletion.");

        foreach (var sql in new[]
        {
            "UPDATE pages SET parent=NULL WHERE parent=$id",
            "UPDATE details SET anchor=NULL WHERE anchor=$id",
            "DELETE FROM facts WHERE owner=$id OR target=$id",
            "DELETE FROM text_links WHERE target=$id",
            "DELETE FROM pins WHERE page=$id",
            "DELETE FROM annotations WHERE page=$id",
            "DELETE FROM revisions WHERE page=$id",
            "DELETE FROM detail_history WHERE page=$id",
            "DELETE FROM overrides WHERE page=$id",
            "DELETE FROM redirects WHERE retired=$id OR retained=$id",
            "DELETE FROM app_data WHERE owner=$id",
            "DELETE FROM details WHERE page=$id",
            "DELETE FROM search_index WHERE page_id=$id",
            "DELETE FROM pages WHERE id=$id"
        })
        {
            using var cmd = Command(sql, ("$id", pid));
            cmd.Transaction = tx;
            cmd.ExecuteNonQuery();
        }
    }

    public Dictionary<Guid, int> WordCounts()
    {
        var map = new Dictionary<Guid, int>();
        using var cmd = Command("""
            SELECT b.page, b.content FROM blocks b JOIN pages p ON p.id=b.page
            WHERE p.space=$w AND p.trashed=0 AND b.kind NOT IN ('sheet','file','results')
            """, ("$w", Space));
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var id = Guid.Parse(r.GetString(0));
            var count = r.GetString(1).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            map[id] = map.GetValueOrDefault(id) + count;
        }
        return map;
    }

    public List<(Guid PageId, Block Block)> ImageBlocks()
    {
        var list = new List<(Guid, Block)>();
        using var cmd = Command("""
            SELECT b.page, b.id, b.content, b.asset, b.presentation FROM blocks b JOIN pages p ON p.id=b.page
            WHERE p.space=$w AND p.trashed=0 AND b.kind='file' AND b.asset IS NOT NULL
            ORDER BY p.title, b.position
            """, ("$w", Space));
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var name = r.GetString(2);
            var ext = Path.GetExtension(name).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp")) continue;
            list.Add((Guid.Parse(r.GetString(0)), new Block(Guid.Parse(r.GetString(1)), BlockTypes.File, name,
                Asset: r.GetString(3), Layout: r.IsDBNull(4) ? null : JsonSerializer.Deserialize<Presentation>(r.GetString(4)))));
        }
        return list;
    }

    private Page ReadPage(Guid id,string space,Microsoft.Data.Sqlite.SqliteTransaction? tx=null)
    {
        var links=ReadLinks(id,tx);
        using var cmd = Command("""
            SELECT p.title,p.revision,p.starred,p.trashed,b.id,b.kind,b.content,b.done,p.parent,b.styles,b.asset,p.locked,b.urls,p.folder,b.cell_styles,b.presentation,b.markdown_source
            FROM pages p JOIN blocks b ON b.page=p.id WHERE p.id=$id AND p.space=$space ORDER BY b.position
            """, ("$id", id.ToString()),("$space",space));
        cmd.Transaction=tx;
        using var rows = cmd.ExecuteReader();
        if (!rows.Read()) throw new InvalidDataException($"Missing page or blocks: {id}");
        var blocks = new List<Block>();
        var page = new Page(id, rows.GetString(0), rows.GetInt64(1), rows.GetBoolean(2), rows.GetBoolean(3), blocks,
            rows.IsDBNull(8) ? null : Guid.Parse(rows.GetString(8)),Locked:rows.GetBoolean(11),Folder:rows.GetBoolean(13));
        do
        {
            var block = new Block(Guid.Parse(rows.GetString(4)), rows.GetString(5), rows.GetString(6), rows.GetBoolean(7),
                rows.IsDBNull(9) ? null : JsonSerializer.Deserialize<SpanStyle[]>(rows.GetString(9)),
                rows.IsDBNull(10) ? null : rows.GetString(10),Urls:rows.IsDBNull(12)?null:JsonSerializer.Deserialize<UrlSpan[]>(rows.GetString(12)),
                CellStyles:rows.IsDBNull(14)?null:JsonSerializer.Deserialize<CellStyle[]>(rows.GetString(14)),
                Layout:rows.IsDBNull(15)?null:JsonSerializer.Deserialize<Presentation>(rows.GetString(15)),
                MarkdownSource:rows.IsDBNull(16)?null:rows.GetString(16));
            if (links.TryGetValue(block.Id,out var items)) block=block with {Links=items.ToArray()};
            BlockTypes.Validate(block);
            blocks.Add(block);
        } while (rows.Read());
        rows.Close();
        return page with {Data=ReadDetails(id,tx)};
    }

    public Page Save(Page page) => Save(page,null);

    private Page Save(Page page,byte[]? asset)
    {
        EnsureWritable();
        if (page.Id == Guid.Empty || page.Blocks.Count == 0 || page.Title is null)
            throw new InvalidDataException();
        foreach (var block in page.Blocks) BlockTypes.Validate(block);

        using var tx = db.BeginTransaction();
        var saved=WritePage(page,asset,tx);
        tx.Commit();
        return saved;
    }

    private Page WritePage(Page page,byte[]? asset,Microsoft.Data.Sqlite.SqliteTransaction tx,string? world=null)
    {
        EnsureWritable();
        var scope=world??Space;
        foreach(var b in page.Blocks) BlockTypes.Validate(b);
        if(page.Locked) throw new InvalidOperationException("Read-only page");
        ValidateScope(page,scope,tx);
        TrackPrevious(page,scope,tx);
        if (asset!=null)
        {
            using var blob=Command("INSERT INTO assets(hash,data) VALUES($hash,$data) ON CONFLICT(hash) DO NOTHING",
                ("$hash",page.Blocks[^1].Asset!),("$data",asset));
            blob.Transaction=tx;
            blob.ExecuteNonQuery();
        }
        var id = page.Id.ToString();
        var sql = page.Revision == 0
            ? "INSERT INTO pages(id,title,starred,trashed,revision,modified,parent,space,folder) VALUES($id,$title,$star,$trash,1,$time,$parent,$world,$folder)"
            : """
              UPDATE pages SET title=$title,starred=$star,trashed=$trash,revision=revision+1,modified=$time,parent=$parent,folder=$folder
              WHERE id=$id AND revision=$revision AND space=$world AND locked=0
              """;
        using var update = Command(sql, ("$id", id), ("$title", page.Title), ("$star", page.Starred),
            ("$trash", page.Trashed), ("$time", DateTime.UtcNow.Ticks));
        update.Transaction = tx;
        update.Parameters.AddWithValue("$folder",page.Folder);
        update.Parameters.AddWithValue("$world",scope);
        update.Parameters.AddWithValue("$parent",(object?)page.Parent?.ToString() ?? DBNull.Value);
        if (page.Revision != 0) update.Parameters.AddWithValue("$revision", page.Revision);
        if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Page revision conflict.");
        WriteDetails(page,tx);

        // Incremental block persistence: diff against existing rows instead of delete-all/reinsert-all.
        var existing = new Dictionary<Guid, (int Pos, string Kind, string Content, bool Done, string? Styles, string? Asset, string? Urls, string? CellStyles, string? Layout, string? Md)>();
        var existingLinks = page.Revision == 0 ? new Dictionary<Guid, List<TextLink>>() : ReadLinks(page.Id, tx);
        if (page.Revision != 0)
        {
            using var readExisting = Command("SELECT id,position,kind,content,done,styles,asset,urls,cell_styles,presentation,markdown_source FROM blocks WHERE page=$id", ("$id", id));
            readExisting.Transaction = tx;
            using var er = readExisting.ExecuteReader();
            while (er.Read())
            {
                existing[Guid.Parse(er.GetString(0))] = (
                    er.GetInt32(1), er.GetString(2), er.GetString(3), er.GetBoolean(4),
                    er.IsDBNull(5) ? null : er.GetString(5), er.IsDBNull(6) ? null : er.GetString(6),
                    er.IsDBNull(7) ? null : er.GetString(7), er.IsDBNull(8) ? null : er.GetString(8),
                    er.IsDBNull(9) ? null : er.GetString(9), er.IsDBNull(10) ? null : er.GetString(10));
            }
        }

        var nextIds = page.Blocks.Select(b => b.Id).ToHashSet();
        foreach (var removed in existing.Keys.Where(k => !nextIds.Contains(k)))
        {
            using var del = Command("DELETE FROM blocks WHERE id=$bid", ("$bid", removed.ToString()));
            del.Transaction = tx;
            del.ExecuteNonQuery();
        }

        bool needsShift = false;
        for (var i = 0; i < page.Blocks.Count; i++)
            if (existing.TryGetValue(page.Blocks[i].Id, out var prev) && prev.Pos != i) { needsShift = true; break; }
        if (needsShift)
        {
            using var shift = Command("UPDATE blocks SET position=position+1000000 WHERE page=$id", ("$id", id));
            shift.Transaction = tx;
            shift.ExecuteNonQuery();
        }

        for (var i = 0; i < page.Blocks.Count; i++)
        {
            var b = page.Blocks[i];
            var stylesJson = b.Styles == null ? null : JsonSerializer.Serialize(b.Styles);
            var urlsJson = b.Urls == null ? null : JsonSerializer.Serialize(b.Urls);
            var cellStylesJson = b.CellStyles == null ? null : JsonSerializer.Serialize(b.CellStyles);
            var layoutJson = b.Layout == null ? null : JsonSerializer.Serialize(b.Layout);
            var mdSource = b.MarkdownSource != null && MarkdownDocument.MatchesSource(b) ? b.MarkdownSource : null;
            bool isExisting = existing.TryGetValue(b.Id, out var prev);

            if (!isExisting)
            {
                using var add = Command("INSERT INTO blocks(id,page,position,kind,content,done,styles,asset,urls,cell_styles,presentation,markdown_source) VALUES($id,$p,$n,$k,$c,$d,$s,$a,$urls,$styles,$layout,$md)",
                    ("$id", b.Id.ToString()), ("$p", id), ("$n", i), ("$k", b.Kind), ("$c", b.Text), ("$d", b.Done));
                add.Transaction = tx;
                add.Parameters.AddWithValue("$md", (object?)mdSource ?? DBNull.Value);
                add.Parameters.AddWithValue("$layout", (object?)layoutJson ?? DBNull.Value);
                add.Parameters.AddWithValue("$styles", (object?)cellStylesJson ?? DBNull.Value);
                add.Parameters.AddWithValue("$urls", (object?)urlsJson ?? DBNull.Value);
                add.Parameters.AddWithValue("$a", (object?)b.Asset ?? DBNull.Value);
                add.Parameters.AddWithValue("$s", (object?)stylesJson ?? DBNull.Value);
                add.ExecuteNonQuery();
            }
            else if (needsShift || prev.Pos != i || prev.Kind != b.Kind || prev.Content != b.Text || prev.Done != b.Done ||
                     prev.Styles != stylesJson || prev.Asset != b.Asset || prev.Urls != urlsJson ||
                     prev.CellStyles != cellStylesJson || prev.Layout != layoutJson || prev.Md != mdSource)
            {
                using var upd = Command("""
                    UPDATE blocks SET position=$n,kind=$k,content=$c,done=$d,styles=$s,asset=$a,urls=$urls,cell_styles=$styles,presentation=$layout,markdown_source=$md
                    WHERE id=$id
                    """, ("$id", b.Id.ToString()), ("$n", i), ("$k", b.Kind), ("$c", b.Text), ("$d", b.Done));
                upd.Transaction = tx;
                upd.Parameters.AddWithValue("$md", (object?)mdSource ?? DBNull.Value);
                upd.Parameters.AddWithValue("$layout", (object?)layoutJson ?? DBNull.Value);
                upd.Parameters.AddWithValue("$styles", (object?)cellStylesJson ?? DBNull.Value);
                upd.Parameters.AddWithValue("$urls", (object?)urlsJson ?? DBNull.Value);
                upd.Parameters.AddWithValue("$a", (object?)b.Asset ?? DBNull.Value);
                upd.Parameters.AddWithValue("$s", (object?)stylesJson ?? DBNull.Value);
                upd.ExecuteNonQuery();
            }

            var prevLinks = existingLinks.GetValueOrDefault(b.Id);
            bool linksUnchanged = isExisting &&
                ((prevLinks == null && b.References.Count == 0) || (prevLinks != null && prevLinks.SequenceEqual(b.References)));
            if (!linksUnchanged)
            {
                if (isExisting)
                {
                    using var delLinks = Command("DELETE FROM text_links WHERE block=$block", ("$block", b.Id.ToString()));
                    delLinks.Transaction = tx;
                    delLinks.ExecuteNonQuery();
                }
                foreach (var link in b.References)
                {
                    using var insert = Command("INSERT INTO text_links VALUES($block,$start,$length,$target,$destination,$locator)",
                        ("$block", b.Id.ToString()), ("$start", link.Start), ("$length", link.Length), ("$target", link.Target.ToString()),
                        ("$destination", (object?)link.Destination?.ToString() ?? DBNull.Value), ("$locator", link.Locator));
                    insert.Transaction = tx;
                    insert.ExecuteNonQuery();
                }
            }
        }
        RefreshSearchRow(page.Id, scope, tx);
        return page with { Revision = page.Revision + 1 };
    }
}
