using Avalonia.Platform.Storage;
using System.Text;

namespace Atrament;

internal sealed partial class Shell
{
    private async void ExportJson()
    {
        if (!Flush()) return;
        try
        {
            var result=await StorageProvider.SaveFilePickerAsync(new()
            {
                Title=t["jsonTitle"],SuggestedFileName="Atrament.json",DefaultExtension="json",
                FileTypeChoices=[new FilePickerFileType("JSON"){ Patterns=["*.json"] }]
            });
            if (result?.TryGetLocalPath() is not string path || !Flush()) return;
            if (File.Exists(path)) { Error(t["exists"]); return; }
            work!.ExportJson(path);
            status.Text=t["exported"];
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    private static readonly FilePickerFileType MarkdownFiles=new("Markdown") { Patterns=["*.md","*.markdown","*.txt"] };
    private static readonly FilePickerFileType Documents=new("DOCX · XLSX · Markdown · TXT · CSV · RTF · ODT · ODS · HTML") { Patterns=["*.docx","*.xlsx","*.md","*.markdown","*.txt","*.csv","*.rtf","*.odt","*.ods","*.html","*.htm"] };

    private async void AddFile(bool markdown)
    {
        if (!Flush() || page is not { ReadOnly:false }) return;
        var destination=page.Id;
        var source=work;
        try
        {
            var selected=(await StorageProvider.OpenFilePickerAsync(new()
            {
                Title=t[markdown ? "importMd" : "file"],
                FileTypeFilter=markdown ? [Documents] : [FilePickerFileTypes.All]
            })).FirstOrDefault();
            if (selected?.TryGetLocalPath() is not string path) return;
            await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
            if (stream.Length>Workspace.MaxAssetBytes) { Error(t["size"]); return; }
            var bytes=new byte[(int)stream.Length];
            await stream.ReadExactlyAsync(bytes);
            if (work!=source || page?.Id!=destination || page.ReadOnly) { Error(t["changed"]); return; }
            if (!Flush()) return;
            if (markdown)
            {
                ImportIntoPage(selected.Name,bytes);
            }
            else
            {
                var before=page;
                page=work!.Attach(before,selected.Name,bytes);
                if (selected.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && page.Blocks[^1].Asset is string pdfHash)
                    IndexPdfAsset(work, pdfHash, bytes);
                CurrentHistory.Record(before);
                RefreshList();
                ShowEditor(page.Blocks.Count-1);
            }
        }
        catch(Exception e) { Error(e.Message); }
    }

    private async void SaveFile(Block block)
    {
        try
        {
            var markdown=block.Kind==BlockTypes.Markdown;
            var bytes=markdown ? Encoding.UTF8.GetBytes(block.Text) : work!.ReadAsset(block);
            var suggested=Path.GetFileName(block.Text);
            if (string.IsNullOrWhiteSpace(suggested) || suggested.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                suggested is "." or "..") suggested="Atrament.bin";
            var result=await StorageProvider.SaveFilePickerAsync(new()
            {
                Title=t["extract"], SuggestedFileName=markdown ? "Atrament.md" : suggested,
                FileTypeChoices=markdown ? [MarkdownFiles] : [FilePickerFileTypes.All]
            });
            if (result?.TryGetLocalPath() is not string target) return;
            if (File.Exists(target)) { Error(t["exists"]); return; }
            var temp=target+"."+Guid.NewGuid()+".tmp";
            try
            {
                await File.WriteAllBytesAsync(temp,bytes);
                File.Move(temp,target,false);
            }
            finally { File.Delete(temp); }
        }
        catch(Exception e) { Error(e.Message); }
    }

}
