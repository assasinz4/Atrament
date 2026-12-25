using System.Text;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace Atrament;

internal sealed record DeepLinkTarget(string? FilePath, string? World, Guid? PageId);

internal sealed partial class Shell
{
    internal static DeepLinkTarget? ParseDeepLink(string? arg)
    {
        if (string.IsNullOrWhiteSpace(arg) || !arg.StartsWith("atrament://", StringComparison.OrdinalIgnoreCase))
            return null;
        if (!Uri.TryCreate(arg, UriKind.Absolute, out var uri)) return null;
        string? file = null, world = null;
        Guid? pageId = null;

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var seg in segments)
            if (Guid.TryParse(seg, out var g)) { pageId = g; break; }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                var k = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var v = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
                if (k == "file" && !string.IsNullOrWhiteSpace(v)) file = v;
                else if (k == "world" && !string.IsNullOrWhiteSpace(v)) world = v;
                else if (k == "page" && Guid.TryParse(v, out var pg)) pageId = pg;
            }
        }
        return new(file, world, pageId);
    }

    private async void CopyDeepLink()
    {
        if (work == null || page == null) return;
        try
        {
            var uri = $"atrament://page/{page.Id}?world={Uri.EscapeDataString(work.Space)}&file={Uri.EscapeDataString(work.FilePath)}";
            if (Clipboard != null) await Clipboard.SetTextAsync(uri);
            status.Text = L("Derin bağlantı kopyalandı", "Deep link copied");
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async void ExportMarkdownVaultDialog(bool singleBundle)
    {
        if (!Flush() || work == null) return;
        try
        {
            string? targetPath;
            if (singleBundle)
            {
                var picked = await StorageProvider.SaveFilePickerAsync(new()
                {
                    Title = L("Kaynak paketi (.md) olarak kaydet", "Save context bundle (.md)"),
                    SuggestedFileName = $"{work.Name}-bundle.md",
                    DefaultExtension = "md",
                    FileTypeChoices = [new FilePickerFileType("Markdown") { Patterns = ["*.md"] }]
                });
                targetPath = picked?.TryGetLocalPath();
            }
            else
            {
                var picked = (await StorageProvider.OpenFolderPickerAsync(new()
                {
                    Title = L("Markdown klasörü için hedef dizin seçin", "Choose destination folder for Markdown vault")
                })).FirstOrDefault();
                targetPath = picked?.TryGetLocalPath();
                if (targetPath != null)
                    targetPath = Path.Combine(targetPath, HubInterchange.SafeFileName(work.Name, work.Id));
            }
            if (string.IsNullOrWhiteSpace(targetPath) || !Flush()) return;
            var summary = await Task.Run(() => work.ExportMarkdownVault(targetPath, null, singleBundle));
            status.Text = L(
                $"{summary.PageCount} sayfa dışa aktarıldı ({summary.LinkCount} bağlantı, {summary.AnnotationCount} PDF notu)",
                $"Exported {summary.PageCount} pages ({summary.LinkCount} links, {summary.AnnotationCount} PDF annotations)");
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async void ImportJsonWorkspaceDialog()
    {
        if (!Flush()) return;
        try
        {
            var jsonFile = (await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = L("Atrament JSON dışa aktarımını seçin", "Select Atrament JSON export"),
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            })).FirstOrDefault();
            if (jsonFile?.TryGetLocalPath() is not string src) return;

            var destFile = await StorageProvider.SaveFilePickerAsync(new()
            {
                Title = L("Yeni çalışma alanı konumu", "New workspace destination"),
                SuggestedFileName = Path.GetFileNameWithoutExtension(src) + ".atrament",
                DefaultExtension = "atrament",
                FileTypeChoices = [new FilePickerFileType("Atrament") { Patterns = ["*.atrament"] }]
            });
            if (destFile?.TryGetLocalPath() is not string dst) return;
            if (File.Exists(dst)) { Error(t["exists"]); return; }

            var imported = await Task.Run(() => Workspace.ImportJson(src, dst));
            CloseActiveWorkspace();
            work = imported;
            SelectInitial();
            LoadSession();
            Remember();
            Draw();
            status.Text = L("JSON çalışma alanı içe aktarıldı", "JSON workspace imported");
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private void CloseActiveWorkspace()
    {
        if (work == null) return;
        SaveSession();
        ResetMap();
        panes?.Close();
        work.Dispose();
        work = null;
        page = null;
        tabs.Clear();
        histories.Clear();
    }

    private async void ApplySereinPatchDialog()
    {
        if (!Flush() || work == null) return;
        try
        {
            var file = (await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = L("Serein yama paketini (.json) seçin", "Select Serein patch file (.json)"),
                FileTypeFilter = [new FilePickerFileType("Serein Patch JSON") { Patterns = ["*.json"] }]
            })).FirstOrDefault();
            if (file?.TryGetLocalPath() is not string path) return;
            var patch = Workspace.ParsePatch(await File.ReadAllTextAsync(path, Encoding.UTF8));
            var preview = work.PreviewPatch(patch);
            var body = new StringBuilder();
            foreach (var d in preview.Descriptions) body.AppendLine("• " + d);
            if (preview.Conflicts.Count > 0)
            {
                body.AppendLine();
                body.AppendLine(L("Çakışmalar:", "Conflicts:"));
                foreach (var c in preview.Conflicts) body.AppendLine("! " + c);
            }
            var box = new TextBox
            {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                Height = 220, Text = body.ToString()
            };
            var window = new Window
            {
                Title = L("Serein Yama Önizlemesi", "Serein Patch Preview"),
                Width = 560, Height = 360, Background = Paper,
                RequestedThemeVariant = RequestedThemeVariant,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var apply = ActionButton(L("Uygula", "Apply"), () =>
            {
                try
                {
                    int n = work.ApplyPatch(patch);
                    if (page != null) page = work.Load(page.Id);
                    RefreshList();
                    ShowEditor();
                    status.Text = L($"{n} yama işlemi uygulandı", $"Applied {n} patch operation(s)");
                    window.Close();
                }
                catch (Exception ex) { Error(ex.Message); }
            }, primary: true);
            apply.IsEnabled = preview.CanApply;
            var cancel = ActionButton(t["cancel"], () => window.Close());
            var header = Label(
                preview.CanApply
                    ? L($"{preview.OperationCount} işlem atomik olarak uygulanmaya hazır.", $"{preview.OperationCount} operation(s) ready to apply atomically.")
                    : L("Çakışma nedeniyle bu yama uygulanamaz.", "This patch cannot be applied due to conflicts."),
                13, preview.CanApply ? Ink : Accent);
            window.Content = new Border
            {
                Padding = new Thickness(18),
                Child = GridOf("*", "Auto,*,48", (header, 0, 0), (box, 0, 1), (Row(cancel, apply), 0, 2))
            };
            await window.ShowDialog(this);
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async void CompactWorkspaceAssets()
    {
        if (!Flush() || work == null) return;
        try
        {
            var res = await Task.Run(() => work.CompactAssets());
            var kb = res.ReclaimedBytes / 1024d;
            status.Text = L(
                $"Sıkıştırıldı · {res.RemovedAssets} kullanılmayan ek silindi ({kb:N1} KB)",
                $"Compacted · removed {res.RemovedAssets} unused asset(s) ({kb:N1} KB)");
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private async void CrossWorldSearchDialog()
    {
        if (!Flush() || work == null) return;
        var window = new Window
        {
            Title = L("Tüm dünyalarda ara", "Search across all worlds"),
            Width = 620, Height = 480, Background = Paper,
            RequestedThemeVariant = RequestedThemeVariant,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var input = new TextBox
        {
            PlaceholderText = L("Başlık, metin, özellik veya PDF içeriği ara…", "Search titles, body, facts, or PDF text…"),
            PlaceholderForeground = Muted
        };
        var results = new StackPanel { Spacing = 4 };
        var countLabel = Label("", 12, Muted);

        void RunSearch()
        {
            results.Children.Clear();
            var q = input.Text?.Trim() ?? "";
            if (q.Length < 2) { countLabel.Text = ""; return; }
            var hits = work.SearchAllWorlds(q);
            countLabel.Text = L($"{hits.Count} sonuç", $"{hits.Count} hit(s)");
            foreach (var hit in hits)
            {
                var worldLabel = string.IsNullOrEmpty(hit.SpaceName) ? hit.SpaceId : hit.SpaceName;
                var label = $"[{worldLabel}]  {DisplayName(hit.Page.Title)}" + (string.IsNullOrEmpty(hit.Snippet) ? "" : $"\n{hit.Snippet}");
                var btn = ActionButton(label, () =>
                {
                    if (work.Space != hit.SpaceId)
                    {
                        SaveSession();
                        work.SwitchWorld(hit.SpaceId);
                        tabs.Clear();
                        histories.Clear();
                    }
                    page = work.Load(hit.Page.Id);
                    OpenTab(page.Id);
                    Draw();
                    window.Close();
                });
                btn.HorizontalAlignment = HorizontalAlignment.Stretch;
                results.Children.Add(btn);
            }
        }

        input.TextChanged += (_, _) => Guard(RunSearch);
        var close = ActionButton(t["close"], () => window.Close());
        window.Content = new Border
        {
            Padding = new Thickness(16),
            Child = GridOf("*", "Auto,Auto,*,46",
                (input, 0, 0),
                (countLabel, 0, 1),
                (new ScrollViewer { Content = results, Margin = new Thickness(0, 8) }, 0, 2),
                (Row(close), 0, 3))
        };
        window.Opened += (_, _) => input.Focus();
        await window.ShowDialog(this);
    }
}
