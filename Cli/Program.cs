using System.Text;
using System.Text.Json;
using Atrament.Core;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    PrintHelp();
    return 0;
}

var command = args[0].ToLowerInvariant();
var positional = new List<string>();
var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

for (int i = 1; i < args.Length; i++)
{
    var arg = args[i];
    if (arg.StartsWith("--", StringComparison.Ordinal))
    {
        if (arg is "--all-worlds" or "--json" or "--bundle" or "--dry-run" or "--include-trash")
            flags.Add(arg);
        else if (i + 1 < args.Length)
            options[arg] = args[++i];
        else
        {
            Console.Error.WriteLine($"Missing value for option {arg}");
            return 1;
        }
    }
    else positional.Add(arg);
}

string? password = options.TryGetValue("--password-env", out var envName) ? Environment.GetEnvironmentVariable(envName) : null;
bool asJson = flags.Contains("--json");
var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

try
{
    switch (command)
    {
        case "info":
        {
            RequireArgs(1, "serein info <workspace.atrament>");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            var worlds = work.Worlds();
            var counts = worlds.Select(w =>
            {
                var pages = work.List(); // active world count if matching
                return new { w.Id, Name = string.IsNullOrEmpty(w.Name) ? "main" : w.Name };
            }).ToArray();
            var payload = new
            {
                work.Id,
                work.Name,
                work.FilePath,
                ActiveWorld = work.Space,
                work.IsEncrypted,
                Worlds = counts,
                ActiveWorldPages = work.List().Count,
                ActiveWorldEntities = work.List(View.Entities).Count,
                ActiveWorldTasks = work.List(View.Tasks).Count
            };
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(payload, jsonOptions));
            else
            {
                Console.WriteLine($"Workspace : {work.Name} ({work.Id})");
                Console.WriteLine($"File      : {work.FilePath}");
                Console.WriteLine($"Encrypted : {work.IsEncrypted}");
                Console.WriteLine($"World     : {work.Space} ({worlds.Count} total)");
                Console.WriteLine($"Pages     : {payload.ActiveWorldPages} active · {payload.ActiveWorldEntities} entities · {payload.ActiveWorldTasks} open tasks");
            }
            return 0;
        }

        case "search":
        {
            RequireArgs(2, "serein search <workspace.atrament> <query> [--all-worlds] [--json]");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            if (flags.Contains("--all-worlds"))
            {
                var hits = work.SearchAllWorlds(positional[1], flags.Contains("--include-trash"));
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(hits, jsonOptions));
                else foreach (var h in hits)
                    Console.WriteLine($"[{(string.IsNullOrEmpty(h.SpaceName) ? h.SpaceId : h.SpaceName)}] {h.Page.Id}  {h.Page.Title}  {(string.IsNullOrEmpty(h.Snippet) ? "" : "· " + h.Snippet)}");
            }
            else
            {
                var hits = work.List(View.Pages, positional[1]);
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(hits, jsonOptions));
                else foreach (var p in hits)
                    Console.WriteLine($"{p.Id}  {p.Title}");
            }
            return 0;
        }

        case "validate":
        {
            RequireArgs(1, "serein validate <workspace.atrament> [--world <id>] [--json]");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            if (options.TryGetValue("--world", out var worldId) && worldId != work.Space)
                throw new InvalidOperationException("Use --world matching active world in read-only mode, or open writable workspace.");
            var findings = work.Index().Check().ToList();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(findings, jsonOptions));
            else if (findings.Count == 0) Console.WriteLine("OK · No consistency issues found.");
            else foreach (var f in findings)
                Console.WriteLine($"{(f.Excepted ? "[EXCEPTED]" : "[ISSUE]")} {f.Code}  page={f.Page}  {f.Detail}");
            return findings.Any(f => !f.Excepted) ? 2 : 0;
        }

        case "export-md":
        {
            RequireArgs(2, "serein export-md <workspace.atrament> <out-dir-or-file> [--bundle]");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            var summary = work.ExportMarkdownVault(positional[1], null, flags.Contains("--bundle"));
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(summary, jsonOptions));
            else Console.WriteLine($"Exported {summary.PageCount} pages ({summary.LinkCount} links, {summary.AnnotationCount} PDF annotations) -> {summary.OutputPath}");
            return 0;
        }

        case "export-json":
        {
            RequireArgs(2, "serein export-json <workspace.atrament> <out.json>");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            work.ExportJson(positional[1]);
            Console.WriteLine($"Exported JSON -> {Path.GetFullPath(positional[1])}");
            return 0;
        }

        case "import-json":
        {
            RequireArgs(2, "serein import-json <in.json> <out.atrament> [--password-env VAR]");
            using var imported = Workspace.ImportJson(positional[0], positional[1], password);
            Console.WriteLine($"Imported workspace '{imported.Name}' ({imported.Id}) -> {imported.FilePath}");
            return 0;
        }

        case "app-data":
        {
            RequireArgs(2, "serein app-data <workspace.atrament> <page-uuid> [--app NAME]");
            using var work = Workspace.OpenReadOnly(positional[0], password);
            var pageId = Guid.Parse(positional[1]);
            options.TryGetValue("--app", out var appFilter);
            var records = work.GetAppData(pageId, appFilter);
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(records, jsonOptions));
            else foreach (var r in records)
                Console.WriteLine($"{r.App}/{r.Kind} (v{r.SchemaVersion}, {r.Updated:O}): {r.Payload}");
            return 0;
        }

        case "apply-patch":
        {
            RequireArgs(2, "serein apply-patch <workspace.atrament> <patch.json> [--dry-run]");
            var patch = Workspace.ParsePatch(File.ReadAllText(positional[1], Encoding.UTF8));
            if (flags.Contains("--dry-run"))
            {
                using var work = Workspace.OpenReadOnly(positional[0], password);
                var preview = work.PreviewPatch(patch);
                if (asJson) Console.WriteLine(JsonSerializer.Serialize(preview, jsonOptions));
                else
                {
                    foreach (var d in preview.Descriptions) Console.WriteLine("  + " + d);
                    foreach (var c in preview.Conflicts) Console.Error.WriteLine("  ! " + c);
                    Console.WriteLine(preview.CanApply ? "DRY-RUN OK" : "DRY-RUN CONFLICTS DETECTED");
                }
                return preview.CanApply ? 0 : 2;
            }
            else
            {
                using var work = Workspace.Open(positional[0], password);
                int count = work.ApplyPatch(patch);
                Console.WriteLine($"Applied {count} operation(s) atomically.");
                return 0;
            }
        }

        case "compact":
        {
            RequireArgs(1, "serein compact <workspace.atrament>");
            using var work = Workspace.Open(positional[0], password);
            var res = work.CompactAssets();
            if (asJson) Console.WriteLine(JsonSerializer.Serialize(res, jsonOptions));
            else Console.WriteLine($"Removed {res.RemovedAssets} unused asset(s), reclaimed {res.ReclaimedBytes:N0} bytes.");
            return 0;
        }

        default:
            Console.Error.WriteLine($"Unknown command: {command}");
            PrintHelp();
            return 1;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine("ERROR: " + ex.Message);
    return 1;
}

void RequireArgs(int count, string usage)
{
    if (positional.Count < count) throw new ArgumentException("Usage: " + usage);
}

static void PrintHelp()
{
    var version=typeof(Program).Assembly.GetName().Version!;
    Console.WriteLine($"Project Serein · Atrament Headless CLI ({version.ToString(3)} Preview)");
    Console.WriteLine("""
    Offline, local-first hub interface for companion apps, scripts & build pipelines.

    Commands:
      info        <file>                          Show workspace metadata & counts (read-only)
      search      <file> <query> [--all-worlds]   Full-text FTS5 + PDF search (read-only)
      validate    <file> [--json]                 Run world consistency checks (exit 2 on issues)
      export-md   <file> <out> [--bundle]         Export Obsidian Markdown tree or single bundle
      export-json <file> <out.json>               Export full canonical JSON archive
      import-json <in.json> <out.atrament>        Reconstruct workspace from JSON archive
      app-data    <file> <page-uuid> [--app X]    Read companion app records attached to a page
      apply-patch <file> <patch.json> [--dry-run] Preview or apply atomic SereinPatch/1 file
      compact     <file>                          Remove unreferenced assets and VACUUM

    Options:
      --password-env <ENV_VAR>   Read encryption passphrase from environment variable
      --json                     Machine-readable JSON output
    """);
}
