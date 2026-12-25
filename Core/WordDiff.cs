using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atrament.Core;

public enum DiffKind { Equal, Added, Removed }
public sealed record DiffToken(DiffKind Kind, string Text);

public static class WordDiff
{
    private static readonly Regex Splitter = new(@"(\s+|[^\s]+)", RegexOptions.NonBacktracking);

    public static List<DiffToken> Compare(string before, string after)
    {
        var a = Splitter.Matches(before ?? "").Select(m => m.Value).ToArray();
        var b = Splitter.Matches(after ?? "").Select(m => m.Value).ToArray();
        if (a.Length == 0 && b.Length == 0) return [];
        if (a.Length == 0) return [new(DiffKind.Added, after ?? "")];
        if (b.Length == 0) return [new(DiffKind.Removed, before ?? "")];

        // Guard against extreme O(N*M) memory on massive documents by falling back to line-level diff.
        if ((long)a.Length * b.Length > 250_000)
        {
            a = (before ?? "").ReplaceLineEndings("\n").Split('\n').Select(x => x + "\n").ToArray();
            b = (after ?? "").ReplaceLineEndings("\n").Split('\n').Select(x => x + "\n").ToArray();
        }
        if ((long)a.Length * b.Length > 250_000)
            return [new(DiffKind.Removed, before ?? ""), new(DiffKind.Added, after ?? "")];

        int m = a.Length, n = b.Length;
        var lcs = new int[m + 1, n + 1];
        for (int i = m - 1; i >= 0; i--)
        for (int j = n - 1; j >= 0; j--)
            lcs[i, j] = a[i] == b[j] ? 1 + lcs[i + 1, j + 1] : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var raw = new List<DiffToken>();
        int x = 0, y = 0;
        while (x < m && y < n)
        {
            if (a[x] == b[y]) { raw.Add(new(DiffKind.Equal, a[x])); x++; y++; }
            else if (lcs[x + 1, y] >= lcs[x, y + 1]) { raw.Add(new(DiffKind.Removed, a[x++])); }
            else { raw.Add(new(DiffKind.Added, b[y++])); }
        }
        while (x < m) raw.Add(new(DiffKind.Removed, a[x++]));
        while (y < n) raw.Add(new(DiffKind.Added, b[y++]));

        // Merge consecutive tokens of the same kind for clean rendering.
        var merged = new List<DiffToken>();
        foreach (var tok in raw)
        {
            if (merged.Count > 0 && merged[^1].Kind == tok.Kind)
                merged[^1] = merged[^1] with { Text = merged[^1].Text + tok.Text };
            else merged.Add(tok);
        }
        return merged;
    }

    public static string PageText(Page page) =>
        page.Title + "\n\n" + string.Join("\n\n", page.Blocks.Where(b => b.Kind != BlockTypes.Query).Select(b => b.Text));
}

public sealed record MatrixCell(bool Present, string Labels, bool EarlySpoiler);
public sealed record MatrixData(Entry[] Scenes, Entry[] Columns, MatrixCell[,] Cells,int TotalColumns=0);

public static class AppearanceMatrix
{
    public static MatrixData Build(WorldIndex index, string? columnKindFilter = null,string? search=null,int offset=0,int limit=40)
    {
        var scenes = index.Entries.Values
            .Where(e => e.Meta.Role is Role.Book or Role.Chapter or Role.Scene or Role.Plot)
            .OrderBy(e => e.Meta.Order).ThenBy(e => e.Title).ToArray();
        var sceneIds=scenes.Select(x=>x.Id).ToHashSet();
        var matches = index.Entries.Values
            .Where(e => !sceneIds.Contains(e.Id) && (string.IsNullOrWhiteSpace(search) || e.Title.Contains(search,StringComparison.CurrentCultureIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(columnKindFilter)
                    ? e.Meta.Role is Role.Character or Role.Mystery || !string.IsNullOrEmpty(e.Info.Kind)
                    : e.Info.Kind.Equals(columnKindFilter, StringComparison.OrdinalIgnoreCase) ||
                      e.Meta.Role.ToString().Equals(columnKindFilter, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(e => e.Title).ThenBy(e=>e.Id).ToArray();
        var columns=matches.Skip(offset).Take(limit).ToArray();

        var cells = new MatrixCell[scenes.Length, columns.Length];
        for (int r = 0; r < scenes.Length; r++)
        {
            var scene = scenes[r];
            for (int c = 0; c < columns.Length; c++)
            {
                var col = columns[c];
                var links = scene.Info.Facts.Where(f => f.Target == col.Id).ToList();
                var back = col.Info.Facts.Where(f => f.Target == scene.Id).ToList();
                var all = links.Concat(back).ToList();
                bool spoiler = all.Any(f => f.Binding?.Reveal is int rev && scene.Meta.Order > 0 && scene.Meta.Order < rev) ||
                    (all.Count > 0 && col.Meta.Reveal is int colRev && scene.Meta.Order > 0 && scene.Meta.Order < colRev);
                var label = string.Join(", ", all.Select(f => f.Binding?.Usage is { Length: > 0 } u ? u : f.Name).Distinct());
                cells[r, c] = new(all.Count > 0, label, spoiler);
            }
        }
        return new(scenes, columns, cells,matches.Length);
    }
}

public sealed record SchemaFieldDef(string Name, bool Required, bool Unique, string[] Options);

public sealed record EmbeddedViewSpec(string ViewType, string Property, string Lanes = "", string Filter = "", int ChartMode = 0)
{
    public const string KanbanKind = "serein.view.kanban";
    public const string ChartKind = "serein.view.chart";

    public Block AsBlock() => new(Guid.NewGuid(), ViewType == "chart" ? ChartKind : KanbanKind, JsonSerializer.Serialize(this));

    public static EmbeddedViewSpec? Parse(Block b)
    {
        if (b.Kind is not (KanbanKind or ChartKind)) return null;
        try { return JsonSerializer.Deserialize<EmbeddedViewSpec>(b.Text); }
        catch { return null; }
    }
}

public sealed partial class Workspace
{
    public List<SchemaFieldDef> SchemaFieldsFor(string entityKind)
    {
        if (string.IsNullOrWhiteSpace(entityKind)) return [];
        var rules = Index().Entries.Values
            .Where(e => e.Meta.Role == Role.Rule && !e.Meta.Complete &&
                e.Info.Categories.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Any(c => c.Equals(entityKind, StringComparison.OrdinalIgnoreCase)));
        var result = new List<SchemaFieldDef>();
        foreach (var rule in rules)
        {
            foreach (var f in rule.Info.Facts)
            {
                string[] opts = f.Value.StartsWith("enum:", StringComparison.OrdinalIgnoreCase)
                    ? f.Value[5..].Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    : [];
                bool unique = f.Value == "!";
                result.Add(new(f.Name, Required: true, Unique: unique, Options: opts));
            }
        }
        return result;
    }
}
