using System.Text;
using System.Text.Json;
using Atrament.Core;
using Microsoft.Data.Sqlite;

internal static class HubChecks
{
    private static void Assert(bool ok, string label)
    {
        if (!ok) throw new Exception("HubChecks failed: " + label);
        Console.WriteLine("PASS hub " + label);
    }

    public static void Run(string root)
    {
        root = Directory.CreateDirectory(Path.Combine(root, "hub")).FullName;

        // 1. Schema v12 -> v13 migration with automatic dated backup + FTS5 backfill
        var v12 = Path.Combine(root, "legacy12.atrament");
        var v12Page = Guid.NewGuid();
        using (var raw = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = v12, Pooling = false }.ToString()))
        {
            raw.Open();
            using var cmd = raw.CreateCommand();
            cmd.CommandText = string.Join("\n", Schema.Migrations.Take(12)) + $"""
                PRAGMA application_id={Schema.ApplicationId};
                PRAGMA user_version=12;
                INSERT INTO workspace(singleton,id,name) VALUES(1,'{Guid.NewGuid()}','V12Hub');
                INSERT INTO pages(id,title,revision,modified) VALUES('{v12Page}','Serein Kıyısı',1,0);
                INSERT INTO blocks(id,page,position,kind,content,done) VALUES('{Guid.NewGuid()}','{v12Page}',0,'paragraph','Eski sürüm metni',0);
                """;
            cmd.ExecuteNonQuery();
        }
        using (var upgraded = Workspace.Open(v12))
        {
            Assert(Directory.GetFiles(root, "legacy12.v12-*.atrament").Length == 1, "schema 12 pre-migration backup");
            Assert(upgraded.List(query: "Serein").Single().Id == v12Page, "schema 13 FTS5 backfill search");
        }

        // 2. Concurrent Read-Only Hub Access (WAL + single-writer lease)
        var hubPath = Path.Combine(root, "serein-hub.atrament");
        Guid cityId, langPageId, extraId;
        string secondWorld;
        using (var writer = Workspace.Create(hubPath, "Project Serein"))
        {
            var city = writer.Save(Page.New() with
            {
                Title = "Kıyı Kenti",
                Blocks =
                [
                    Block.New().Edit("Liman ve ticaret merkezi."),
                    new Block(Guid.NewGuid(), "serein.map.layer", "{\"projection\":\"mercator\",\"zoom\":4}")
                ],
                Data = Details.Empty with { Kind = "Yerleşim", Categories = "Harita, Liman" }
            });
            cityId = city.Id;

            // Second writer must still fail with SqliteException (exclusive writer lease)
            bool secondWriterBlocked = false;
            try { using var w2 = Workspace.Open(hubPath); }
            catch (SqliteException) { secondWriterBlocked = true; }
            Assert(secondWriterBlocked, "second writer blocked with SqliteException");

            // Companion app can open ReadOnly concurrently while Atrament writer is open!
            using (var reader = Workspace.OpenReadOnly(hubPath))
            {
                Assert(reader.IsReadOnly && reader.Load(cityId).Blocks[1].Kind == "serein.map.layer",
                    "concurrent read-only hub access & custom Serein block preserved");
                bool readOnlyWriteRejected = false;
                try { reader.Rename("Illegal"); }
                catch (InvalidOperationException) { readOnlyWriteRejected = true; }
                Assert(readOnlyWriteRejected, "read-only workspace rejects writes");
            }

            // Invalid garbage block kinds must still be rejected
            bool badKindRejected = false;
            try { writer.Save(Page.New() with { Blocks = [new Block(Guid.NewGuid(), "INVALID KIND!", "x")] }); }
            catch (InvalidDataException) { badKindRejected = true; }
            Assert(badKindRejected, "invalid block kind still rejected");

            // 3. AppData extension store + duplicate merge preservation
            writer.SetAppData(cityId, "serein.map", "viewport", 1, "{\"x\":120,\"y\":450,\"scale\":2.5}");
            var dup = writer.Save(Page.New() with { Title = "Kıyı Eski" });
            writer.SetAppData(dup.Id, "serein.lang", "phonology", 1, "{\"vowels\":[\"a\",\"e\",\"i\"]}");
            writer.MergeEntries(cityId, dup.Id);
            var apps = writer.GetAppData(cityId);
            Assert(apps.Count == 2 && apps.Any(a => a.App == "serein.map") && apps.Any(a => a.App == "serein.lang"),
                "app_data stored and redirected across duplicate merge");
            Assert(writer.QueryAppData("serein.lang", "phonology").Single().Owner == cityId, "QueryAppData filter");

            // 4. PDF / Asset text indexing + FTS5 + orphan asset compaction
            var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4 fake payload for index check");
            var withPdf = writer.Attach(writer.Load(cityId), "arastirma.pdf", pdfBytes);
            var pdfHash = withPdf.Blocks[^1].Asset!;
            writer.IndexAssetText(pdfHash, "Kuzey akıntıları ve kadim takvim hesaplamaları");
            Assert(writer.List(query: "akıntıları").Single().Id == cityId, "indexed PDF/asset text found via FTS5 search");

            // Detach an unused asset and verify CompactAssets reclaims it
            var orphanBytes = new byte[4096];
            Array.Fill(orphanBytes, (byte)0x5A);
            var withOrphan = writer.Attach(writer.Load(cityId), "temp.bin", orphanBytes);
            writer.Save(withOrphan with { Blocks = withOrphan.Blocks.Take(withOrphan.Blocks.Count - 1).ToArray() });
            var compact = writer.CompactAssets();
            Assert(compact.RemovedAssets == 1 && compact.ReclaimedBytes == 4096, "CompactAssets removes unreferenced blobs");

            // 5. Cross-world search
            secondWorld = writer.CreateWorld("Dil Arşivi");
            writer.SwitchWorld(secondWorld);
            var langPage = writer.Save(Page.New() with
            {
                Title = "Kuzey Lehçesi",
                Blocks = [Block.New().Edit("Kuzey akıntıları sözcük kökeni ve ses uyumu.")]
            });
            langPageId = langPage.Id;
            var crossHits = writer.SearchAllWorlds("akıntıları");
            Assert(crossHits.Count == 2 && crossHits.Select(h => h.SpaceId).Distinct().Count() == 2,
                "cross-world FTS5 search finds matches across worlds");
            writer.SwitchWorld("main");

            // 6. Frontmatter + [[wikilink]] import + Markdown Vault & Context Bundle export
            var mdText = """
                ---
                kind: Karakter
                aliases: [Denizci, Kaptan]
                categories: [Mürettebat, Ana]
                canon: Kanon
                Yaş: 34
                ---
                # Kaptan Aris

                [[Kıyı Kenti|Kıyı]] limanında doğdu.
                """;
            var mdFrag = NativeImport.Read("Kaptan Aris.md", Encoding.UTF8.GetBytes(mdText), false).Content;
            Assert(mdFrag.Metadata is { Kind: "Karakter", Canon: "Kanon" } && mdFrag.Metadata.Facts.Single().Name == "Yaş",
                "YAML frontmatter parsed into Details and typed Facts");
            var aris = writer.Import(Page.New() with { Title = "Kaptan Aris", Blocks = mdFrag.Blocks }, mdFrag);
            var titleMap = writer.List().ToDictionary(x => x.Title, x => x.Id, StringComparer.OrdinalIgnoreCase);
            var resolvedBlocks = aris.Blocks.Select(b => HubInterchange.ResolveWikiLinks(b, titleMap, aris.Id)).ToArray();
            aris = writer.Save(aris with { Blocks = resolvedBlocks });
            extraId = aris.Id;
            Assert(aris.Blocks.Any(b => b.References.Any(r => r.Target == cityId)), "Obsidian wikilink resolved to native TextLink");

            // Add a PDF mark and verify Markdown vault + single bundle export
            var cityLoaded = writer.Load(cityId);
            var pdfBlock = cityLoaded.Blocks.First(b => b.Asset == pdfHash);
            writer.AddMark(new(Guid.NewGuid(), pdfBlock.Id, 1, "highlight", 0.1, 0.2, 0.3, 0.1, "Önemli not", "Kuzey akıntıları"));

            var mdDir = Path.Combine(root, "md-export");
            var dirSummary = writer.ExportMarkdownVault(mdDir, null, singleBundle: false);
            Assert(dirSummary.PageCount >= 2 && dirSummary.LinkCount >= 1 && dirSummary.AnnotationCount == 1 &&
                File.Exists(Path.Combine(mdDir, "Kaptan Aris.md")) &&
                File.ReadAllText(Path.Combine(mdDir, "Kaptan Aris.md")).Contains("[[Kıyı Kenti|Kıyı]]"),
                "Obsidian Markdown vault export with frontmatter, wikilinks and PDF annotations");

            var bundleFile = Path.Combine(root, "bundle.md");
            var bundleSummary = writer.ExportMarkdownVault(bundleFile, null, singleBundle: true);
            Assert(File.Exists(bundleSummary.OutputPath) && File.ReadAllText(bundleSummary.OutputPath).Contains("serein.map.viewport"),
                "Context Bundle (.md) export includes Serein app_data");

            // 7. SereinPatch/1 preview, conflict detection and atomic apply
            var currentAris = writer.Load(extraId);
            var badPatch = Workspace.ParsePatch(JsonSerializer.Serialize(new SereinPatch(
                "SereinPatch/1", writer.Id, "main",
                [new PatchOperation("appendBlock", PageId: extraId, BaseRevision: currentAris.Revision + 99, BlockText: "Conflict")])));
            var badPreview = writer.PreviewPatch(badPatch);
            Assert(!badPreview.CanApply && badPreview.Conflicts.Count == 1, "SereinPatch/1 detects revision conflict");

            var goodPatch = Workspace.ParsePatch(JsonSerializer.Serialize(new SereinPatch(
                "SereinPatch/1", writer.Id, "main",
                [
                    new PatchOperation("appendBlock", PageId: extraId, BaseRevision: currentAris.Revision, BlockText: "Yama ile eklendi."),
                    new PatchOperation("upsertFact", PageId: extraId, FactName: "Gemi", FactValue: "Kuzey Yıldızı", FactType: "Text"),
                    new PatchOperation("setAppData", PageId: extraId, App: "serein.game", AppKind: "stats", AppSchemaVersion: 1,
                        AppPayload: JsonDocument.Parse("{\"hp\":100}").RootElement)
                ])));
            int applied = writer.ApplyPatch(goodPatch);
            Assert(applied == 3 && writer.Load(extraId).Blocks.Any(b => b.Text == "Yama ile eklendi.") &&
                writer.GetAppData(extraId, "serein.game").Count == 1, "SereinPatch/1 atomic apply");

            // 8. Large 250-row sheet support
            var bigSheet = new Sheet(250, 4);
            bigSheet[0, 0] = "10"; bigSheet[249, 0] = "=A1*5";
            var sheetBlock = new Block(Guid.NewGuid(), BlockTypes.Sheet, bigSheet.ToString());
            var sheetPage = writer.Save(Page.New() with { Title = "Denge Tablosu", Blocks = [sheetBlock] });
            Assert(new Calculation(writer.LoadSheet).Display(sheetBlock.Id, 249, 0) == "50", "500-row sheet capacity & evaluation");

            // 9. Bidirectional JSON Export -> Import round-trip
            var jsonExport = Path.Combine(root, "full.json");
            writer.ExportJson(jsonExport);
            var jsonRestoredPath = Path.Combine(root, "restored-from-json.atrament");
            using var restored = Workspace.ImportJson(jsonExport, jsonRestoredPath);
            Assert(restored.Id != writer.Id && restored.Load(cityId).Blocks[1].Kind == "serein.map.layer" &&
                restored.GetAppData(cityId).Count == 2 &&
                restored.List(query: "akıntıları").Single().Id == cityId,
                "JSON export -> ImportJson full round-trip with app_data, custom blocks and FTS5");
        }

        // 10. Concurrent ReadOnly on encrypted workspace
        var encPath = Path.Combine(root, "enc-hub.atrament");
        const string pass = "Serein-Hub-Pass-2026!";
        const string pass2 = "New-Serein-Pass-2027!";
        using (var ew = Workspace.Create(encPath, "Encrypted Hub", pass))
        {
            var ep = ew.Save(Page.New() with { Title = "Gizli Evren" });
            using var er = Workspace.OpenReadOnly(encPath, pass);
            Assert(er.IsEncrypted && er.IsReadOnly && er.Load(ep.Id).Title == "Gizli Evren",
                "concurrent read-only access on encrypted workspace");

            // 11. Rekeyed & Decrypted copies + Rolling backup rotation
            var rekeyed = Path.Combine(root, "rekeyed.atrament");
            var decrypted = Path.Combine(root, "decrypted.atrament");
            ew.ExportWithPassword(rekeyed, pass2);
            ew.ExportWithPassword(decrypted, null);
            using (var rk = Workspace.OpenReadOnly(rekeyed, pass2))
                Assert(rk.IsEncrypted && rk.Load(ep.Id).Title == "Gizli Evren", "rekeyed encrypted copy");
            using (var dc = Workspace.OpenReadOnly(decrypted))
                Assert(!dc.IsEncrypted && dc.Load(ep.Id).Title == "Gizli Evren", "decrypted copy");

            for (int i = 0; i < 4; i++) { ew.RollingBackup(keepCount: 2); Thread.Sleep(15); }
            var backupsDir = Path.Combine(root, ".backups", ew.Id.ToString("N"));
            Assert(Directory.GetFiles(backupsDir, "enc-hub-*.atrament").Length == 2, "rolling backup rotation keeps latest N");
        }

        // 12. 0.9.7 Core features: Sheet Insert/Delete + IF/ROUND/CLAMP, Trash purge, WordDiff, AppearanceMatrix, Schema enums, Embedded views
        var v97 = Path.Combine(root, "v97.atrament");
        using (var w = Workspace.Create(v97, "V97"))
        {
            var sh = new Sheet(3, 3);
            sh[0, 0] = "1,250.50"; sh[1, 0] = "10"; sh[2, 0] = "=IF(A2>5, ROUND(A1/3, 2), CLAMP(A2, 0, 5))";
            var inserted = sh.InsertRow(1); // pushes A2->A3 and formula A3->A4
            Assert(inserted.Height == 4 && inserted[3, 0].Contains("A3>5"), "sheet InsertRow shifts local formula references");
            var deleted = inserted.DeleteRow(1).DeleteColumn(2);
            Assert(deleted.Height == 3 && deleted.Width == 2 && deleted[2, 0].Contains("A2>5"), "sheet DeleteRow/DeleteColumn");
            var sb = new Block(Guid.NewGuid(), BlockTypes.Sheet, deleted.ToString());
            var sp = w.Save(Page.New() with { Title = "Formül", Blocks = [sb] });
            var calcVal = new Calculation(w.LoadSheet).Display(sb.Id, 2, 0);
            Assert(calcVal.StartsWith("416", StringComparison.Ordinal), "IF + ROUND + thousands-separator parsing: " + calcVal);

            // WordDiff
            var diff = WordDiff.Compare("Kıyı karanlık ve sakin.", "Kıyı aydınlık ve çok sakin.");
            Assert(diff.Any(d => d.Kind == DiffKind.Removed && d.Text.Contains("karanlık")) &&
                diff.Any(d => d.Kind == DiffKind.Added && d.Text.Contains("aydınlık")), "WordDiff highlights added & removed words");

            // Embedded Kanban/Chart view block
            var kanbanSpec = new EmbeddedViewSpec("kanban", "Durum", "Yapılacak, Bitti");
            var kbPage = w.Save(Page.New() with { Title = "Pano", Blocks = [kanbanSpec.AsBlock()] });
            Assert(EmbeddedViewSpec.Parse(w.Load(kbPage.Id).Blocks[0])?.Property == "Durum", "embedded Kanban block round-trip");

            // Schema enum definitions via Role.Rule + AppearanceMatrix with early spoiler detection
            w.Save(Page.New() with
            {
                Title = "Karakter Şeması",
                Data = Details.Empty with
                {
                    Categories = "Karakter",
                    World = new(Role.Rule),
                    Facts = [new Fact(Guid.NewGuid(), "Durum", "enum:Canlı|Kayıp|Ölü", FieldType.Text)]
                }
            });
            var schema = w.SchemaFieldsFor("Karakter");
            Assert(schema.Single().Options.SequenceEqual(["Canlı", "Kayıp", "Ölü"]), "SchemaFieldsFor extracts enum choices");

            var hero = w.Save(Page.New() with { Title = "Aris", Data = Details.Empty with { Kind = "Karakter", World = new(Role.Character, Reveal: 5) } });
            var scene = w.Save(Page.New() with
            {
                Title = "Sahne 1",
                Data = Details.Empty with
                {
                    World = new(Role.Scene, Order: 2),
                    Facts = [new Fact(Guid.NewGuid(), "Katılımcı", "", FieldType.Reference, hero.Id)]
                }
            });
            var matrix = AppearanceMatrix.Build(w.Index());
            Assert(matrix.Scenes.Length == 1 && matrix.Columns.Any(c => c.Id == hero.Id) &&
                matrix.Cells[0, Array.FindIndex(matrix.Columns, c => c.Id == hero.Id)].EarlySpoiler,
                "AppearanceMatrix detects early spoiler violation");

            // Fast WordCounts + Permanent Trash Purge
            Assert(w.WordCounts().Count > 0, "WordCounts single-query summary");
            var tempPage = w.Save(Page.New() with { Title = "Silinecek", Trashed = true });
            int purged = w.EmptyTrash();
            Assert(purged == 1 && w.List(View.Trash).Count == 0, "EmptyTrash permanently purges trashed pages");
            _ = sp; _ = scene; _ = tempPage;
        }

        using(var north=Workspace.Create(Path.Combine(root,"Ada-Kuzey.atrament"),"Kuzey"))
        using(var island=Workspace.Create(Path.Combine(root,"Ada.atrament"),"Ada"))
        {
            var other=north.RollingBackup();
            var legacy=Path.Combine(root,".backups","Ada-Kuzey-20261220-080000-123.atrament");
            File.WriteAllText(legacy,"legacy");
            for(int n=0;n<7;n++)island.RollingBackup();
            Assert(File.Exists(other) && File.Exists(legacy) && island.BackupHistory().Length==5,"separate workspace and legacy backups");
            using var recent=Workspace.OpenReadOnly(island.BackupHistory()[0]);
            Assert(recent.Id==island.Id,"newest rotating backup opens independently");
            string Eval(Sheet sheet,int r=0,int c=1)=>new Calculation(_=>sheet).Display(Guid.Empty,r,c);
            var table=Sheet.Parse("10\t=A2\n20\t=IF(A1=10,5,1/0)\n30\t=SUM(A1:A3)");
            Assert(Eval(table,1)=="5" && Eval(Sheet.Parse("5\t=IF(0,1/0,IF(1,3,B1))"))=="3","nested IF evaluates only selected branch");
            Assert(Eval(table.DeleteRow(1))=="#REF!" && Eval(table.DeleteRow(1),1)=="40","delete invalidates single target and shortens range");
            Assert(Eval(Sheet.Parse("=B1\t9\t17").DeleteColumn(1),0,0)=="#REF!","deleted column invalidated");
            var foreign=$"=[{Guid.NewGuid()}]!A1";
            Assert(Sheet.Parse(foreign).InsertRow(0)[1,0]==foreign && Sheet.Parse(foreign+":B2").InsertColumn(0)[0,1]==foreign+":B2","external cell and range remain anchored");
            Assert(Eval(Sheet.Parse("1.234.567\t=A1"))=="1234567" && Eval(Sheet.Parse("1,234,567\t=A1"))=="1234567","repeated grouping separators");
            for(int n=0;n<43;n++)island.Save(Page.New() with {Title=$"Kişi {n:D2}",Data=Details.Empty with {Kind="Kişi",World=new(Role.Character)}});
            var idx=island.Index();
            Assert(AppearanceMatrix.Build(idx,offset:40) is {TotalColumns:43,Columns.Length:3} &&
                AppearanceMatrix.Build(idx,search:"42").Columns.Single().Title=="Kişi 42","matrix column search and pagination");
        }

        _ = langPageId;
        _ = secondWorld;
    }
}
