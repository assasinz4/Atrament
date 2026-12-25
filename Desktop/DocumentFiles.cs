using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using Avalonia.Input.Platform;

namespace Atrament;

internal sealed partial class Shell
{
    private void ImportIntoPage(string filename,byte[] bytes)
    {
        var conversion=NativeImport.Read(filename,bytes,false);
        ImportBlocks(conversion.Content);
        if(conversion.Warnings.Count==0)return;
        message.Text=string.Join(" · ",conversion.Warnings.Select(k=>k.Contains('#')?k:t[k]));
        banner.IsVisible=true;
    }

    private void ImportBlocks(Fragment fragment)
    {
        if(!Flush() || page!.ReadOnly || fragment.Blocks.Count==0)return;
        var prior=page;
        page=work!.Import(page with {Blocks=[..page.Blocks,..fragment.Blocks]},fragment);
        CurrentHistory.Record(prior);RefreshList();ShowEditor(prior.Blocks.Count);
    }
    private void FileActions(Block block,List<(string,Action)> commands,ref Control body)
    {
        var ext=Path.GetExtension(block.Text).ToLowerInvariant();
        if(ext==".wav")
        {
            body=new StackPanel {Children={body,ActionButton(L("Sesi oynat","Play audio"),()=>RecordSoundCore(block))}};
        }
        else if(ext==".pdf")
        {
            commands.Insert(0,(t["pdfView"],()=>PdfView(block)));
            body=new StackPanel {Children={body,ActionButton(t["pdfView"],()=>PdfView(block),"pages")}};
        }
        else if(ext is ".docx" or ".xlsx" or ".txt" or ".md" or ".markdown" or ".ods" or ".odt" or ".csv" or ".rtf" or ".html" or ".htm")
        {
            if(!page!.ReadOnly)commands.Insert(0,(t["importOffice"],()=>ImportIntoPage(block.Text,work!.ReadAsset(block))));
        }
        else if(ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
        {
            try
            {
                using var input=new MemoryStream(work!.ReadAsset(block));
                var bitmap=Bitmap.DecodeToWidth(input,900);
                var preview=PreviewImage(block,bitmap);
                int idx=page!.Blocks.ToList().FindIndex(x=>x.Id==block.Id);
                if(!page.ReadOnly)commands.Add((L("Görsel yerleşimi","Image layout"),()=>ParagraphDialog(idx)));
                preview.DetachedFromVisualTree+=(_,_)=>bitmap.Dispose();
                var cardActions=Row(
                    ActionButton(t["copy"],()=>CopyImage(block)),
                    ActionButton(t["extract"],()=>SaveFile(block),"download",true));
                if(!page.ReadOnly)
                {
                    cardActions.Children.Insert(0,ActionButton(L("Yerleşim","Layout"),()=>ParagraphDialog(idx)));
                    cardActions.Children.Insert(0,ActionButton(L("Tuval","Canvas"),()=>CanvasDialog(idx)));
                }
                var captionText=string.IsNullOrWhiteSpace(block.Layout?.Caption)?block.Text:$"{block.Layout!.Caption}  ·  {block.Text}";
                var footer=GridOf("*,Auto","Auto",(Label(captionText,12,Muted),0,0),(cardActions,1,0));
                body=new Border
                {
                    Background=Side,BorderBrush=Rule,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),
                    Padding=new Thickness(10),Margin=new Thickness(0,4),
                    Child=new StackPanel { Spacing=8, Children={ preview, footer } }
                };
                commands.Add((t["copy"],()=>CopyImage(block)));
            }
            catch(Exception ex){ToolTip.SetTip(body,ex.Message);}
        }
    }

    private async void CopyImage(Block block)
    {
        try
        {
            using var input=new MemoryStream(work!.ReadAsset(block));
            await Clipboard!.SetBitmapAsync(new Bitmap(input));
        }
        catch(Exception ex){Error(ex.Message);}
    }
    private async void ExportOffice()
    {
        if(!Flush() || page==null)return;
        var current=page;
        try
        {
            var types=new[]{"docx","xlsx","md","txt"}.Select(s=>new FilePickerFileType(s.ToUpperInvariant()){Patterns=["*."+s]}).ToArray();
            var stem=string.Concat(current.Title.Split(Path.GetInvalidFileNameChars())).Trim().TakeText(85);
            var result=await StorageProvider.SaveFilePickerAsync(new() {Title=t["exportOffice"],SuggestedFileName=(stem.Length>0?stem:"Atrament")+".docx",FileTypeChoices=types});
            if(result?.TryGetLocalPath() is not string path)return;
            var bytes=Office.Write(Path.GetExtension(path).ToLowerInvariant(),current);
            await using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            await stream.WriteAsync(bytes);
            status.Text=Path.GetExtension(path).TrimStart('.').ToUpperInvariant()+L(" kaydedildi"," saved");
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
