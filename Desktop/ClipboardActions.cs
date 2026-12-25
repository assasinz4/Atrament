using Avalonia.Input;
using Avalonia.Input.Platform;
using System.Text;

namespace Atrament;

internal sealed partial class Shell
{
    private static readonly DataFormat<byte[]> HtmlFormat=DataFormat.CreateBytesPlatformFormat(OperatingSystem.IsWindows()?"HTML Format":"text/html");
    private static readonly DataFormat<string> Ticket=DataFormat.CreateStringApplicationFormat("atrament-fragment");
    private (string Token,Guid Workspace,string World,Block Value)? copied;

    private async Task CopyBlock(Block block)
    {
        var token=Guid.NewGuid().ToString();
        var data=new DataTransfer();
        var item=new DataTransferItem();
        item.SetText(block.Text);item.Set(HtmlFormat,Interchange.ClipboardHtml(block));item.Set(Ticket,token);
        data.Add(item);
        var source=(token,work!.Id,work.Space,block);
        await Clipboard!.SetDataAsync(data);
        copied=source;
    }
    private async void CopyAddress(string url)
    {
        try{await Clipboard!.SetTextAsync(url);}catch(Exception ex){Error(ex.Message);}
    }
    private async void CopySelection(TextBox box,int i,bool cut)
    {
        try
        {
            int lo=Math.Min(box.SelectionStart,box.SelectionEnd),hi=Math.Max(box.SelectionStart,box.SelectionEnd);
            if(lo==hi)return;
            var original=page!.Blocks[i];
            int stamp=generation;
            await CopyBlock(Paragraphs.Slice(original,lo,hi));
            if(cut && !box.IsReadOnly && stamp==generation && box.Text==original.Text)
            {
                box.SelectionStart=lo;box.SelectionEnd=hi;box.SelectedText="";
            }
        }catch(Exception ex){Error(ex.Message);}
    }

    private async Task<Fragment> ReadClip(bool grid)
    {
        var fragment=new Fragment();
        if(copied is { } local && local.Workspace==work!.Id && local.World==work.Space &&
            await Clipboard!.TryGetValueAsync(Ticket)==local.Token)
        {
            fragment.Blocks.Add(local.Value with {Id=Guid.NewGuid()});return fragment;
        }
        var text=await Clipboard!.TryGetTextAsync();
        if(await Clipboard!.TryGetValueAsync(HtmlFormat) is byte[] bytes)
        {
            var html=Encoding.UTF8.GetString(bytes).TrimEnd('\0');
            int start=html.IndexOf("<!--StartFragment-->",StringComparison.OrdinalIgnoreCase);
            int end=html.IndexOf("<!--EndFragment-->",StringComparison.OrdinalIgnoreCase);
            if(start>=0 && end>start)html=html[(start+20)..end];
            else if(html.IndexOf('<') is int first && first>=0)html=html[first..];
            var rich=Interchange.Html(html);
            if(rich.Blocks.Count>0 && (!grid || rich.Blocks[0].Kind==BlockTypes.Sheet)) return rich;
        }
        if(!string.IsNullOrEmpty(text))
        {
            text=text.ReplaceLineEndings("\n");
            if(text.Contains('\t') || grid && text.Contains('\n'))
                fragment.Blocks.Add(Interchange.Table(text.TrimEnd('\n').Split('\n').Select(x=>x.Split('\t')).ToArray()));
            else if(!grid && MarkdownDocument.LooksFormatted(text))fragment.Blocks.AddRange(MarkdownDocument.Parse(text));
            else foreach(var line in text.Split('\n'))fragment.Blocks.Add(Block.New() with {Text=line});
        }
        else if(!grid && await Clipboard!.TryGetBitmapAsync() is { } bitmap)
        {
            using(bitmap)
            using(var stream=new MemoryStream()){bitmap.Save(stream);fragment.Image(stream.ToArray(),"image.png");}
        }
        return fragment;
    }

    private async void PasteSelection(TextBox box,int i)
    {
        if(box.IsReadOnly || page!.ReadOnly)return;
        try
        {
            int stamp=generation;
            int lo=Math.Min(box.SelectionStart,box.SelectionEnd),hi=Math.Max(box.SelectionStart,box.SelectionEnd);
            var original=page.Blocks[i];
            if(picking?.Box==box)
            {
                var pasted=await Clipboard!.TryGetTextAsync();
                if(picking?.Box==box && stamp==generation && pasted!=null)box.SelectedText=pasted.ReplaceLineEndings(" ");
                return;
            }
            var fragment=await ReadClip(false);
            if(generation!=stamp || page.Blocks[i]!=original || fragment.Blocks.Count==0)return;
            var items=fragment.Blocks;
            if(original.Layout?.Fence==null && items.Any(b=>b.Text.Contains("[[")||b.Text.Contains("](")))
            {
                var catalog=work!.NoteIndex(page);
                for(int j=0;j<items.Count;j++)
                    items[j]=catalog.ResolveMarkup(page.Id,items[j]);
                inlineChanged|=items.Any(b=>b.References.Count>0);
            }
            var left=Paragraphs.Slice(original,0,lo);
            var right=Paragraphs.Slice(original,hi,original.Text.Length);
            if(DocumentCommands.Convertible(items[0]))
            {
                if(original.Text=="" && original.Kind==BlockTypes.Paragraph && original.Layout==null)
                    items[0]=items[0] with {Id=original.Id};
                else items[0]=Paragraphs.Concat(left,items[0]);
            }
            else if(lo>0)items.Insert(0,left);
            else items[0]=items[0] with {Id=original.Id};
            int caret=items[^1].Text.Length;
            if(DocumentCommands.Convertible(items[^1]))items[^1]=Paragraphs.Concat(items[^1],right);
            else {items.Add(right with {Id=Guid.NewGuid(),Kind=BlockTypes.Paragraph,Done=false});caret=0;}
            var blocks=page.Blocks.ToList();
            blocks.RemoveAt(i);blocks.InsertRange(i,items);
            var next=page with {Blocks=blocks};
            if(fragment.Images.Count>0)
            {
                if(!Flush())return;
                var previous=page;
                page=work!.Import(next with {Revision=previous.Revision},fragment);
                CurrentHistory.Record(previous);RefreshList();
            }
            else Changed(next);
            ShowEditor(i+items.Count-1,caret);
        }
        catch(Exception ex){Error(ex.Message);}
    }

    private async void CopyGrid(Sheet sheet)
    {
        try{await CopyBlock(Block.New(BlockTypes.Sheet) with {Text=sheet.ToString()});}
        catch(Exception ex){Error(ex.Message);}
    }
    private void RangeDialog(Sheet sheet,int r,int c)
    {
        var last=Box();last.Text=Sheet.Address(sheet.Height-1,sheet.Width-1);
        Form(t["copyRange"],new StackPanel {Children={Label(Sheet.Address(r,c)),Input("toCell",last)}},()=>
        {
            if(!CellAt(last.Text??"",sheet,out int row,out int col) || row<r || col<c)return false;
            var part=new Sheet(row-r+1,col-c+1);
            for(int i=r;i<=row;i++)for(int j=c;j<=col;j++)part[i-r,j-c]=sheet[i,j];
            CopyGrid(part);return true;
        });
    }
    private async void PasteGrid(TextBox box,Sheet sheet,int r,int c,Action<Sheet> store)
    {
        try
        {
            int stamp=generation;
            var fragment=await ReadClip(true);
            if(stamp!=generation || fragment.Blocks.Count==0)return;
            var first=fragment.Blocks[0];
            if(first.Kind==BlockTypes.Sheet)store(Interchange.PasteRange(sheet,Sheet.Parse(first.Text),r,c));
            else {box.Focus();box.SelectedText=first.Text;}
        }catch(Exception ex){Error(ex.Message);}
    }
}
