namespace Atrament.Core;

public static class Paragraphs
{
    public static Block Slice(Block b,int start,int end)
    {
        var styles=b.Spans.Where(s=>s.Start<end && s.End>start)
            .Select(s=>new SpanStyle(Math.Max(start,s.Start)-start,Math.Min(s.End,end)-Math.Max(start,s.Start),s.Style))
            .Where(s=>s.Length>0).ToArray();
        var links=b.References.Where(x=>x.Start<end && x.End>start)
            .Select(x=>new TextLink(Math.Max(start,x.Start)-start,Math.Min(x.End,end)-Math.Max(start,x.Start),x.Target,x.Destination,x.Locator))
            .Where(x=>x.Length>0).ToArray();
        var urls=b.Urls?.Where(x=>x.Start<end && x.End>start).Select(x=>new UrlSpan(Math.Max(start,x.Start)-start,
            Math.Min(x.End,end)-Math.Max(start,x.Start),x.Url)).Where(x=>x.Length>0).ToArray();
        return b with {MarkdownSource=start==0&&end==b.Text.Length?b.MarkdownSource:null,Text=b.Text[start..end],Urls=urls,Styles=styles.Length==0 ? null : styles,Links=links.Length==0 ? null : links};
    }

    public static Page Split(this Page page,int index,int start,int end)
    {
        var blocks=page.Blocks.ToList();
        var b=blocks[index];
        if(b.Kind is BlockTypes.Sheet or BlockTypes.File or BlockTypes.Markdown || start>end) throw new InvalidOperationException();
        var next=b.Kind==BlockTypes.Task && b.Text.Length>0 ? BlockTypes.Task : BlockTypes.Paragraph;
        var marker=b.Layout?.Marker??"";
        if(marker.Length>1 && int.TryParse(marker[..^1],out var number))marker=(number+1).ToString()+marker[^1];
        blocks[index]=Slice(b,0,start);
        blocks.Insert(index+1,Slice(b,end,b.Text.Length) with {Id=Guid.NewGuid(),Kind=next,Done=false,Layout=b.Layout is {} l?l with {Note="",Citation="",Canvas=null,Level=1,Marker=marker,Fence=null}:null});
        return page with {Blocks=blocks};
    }

    public static Page Join(this Page page,int index)
    {
        var blocks=page.Blocks.ToList();
        var first=blocks[index];var last=blocks[index+1];
        if(first.Kind!=BlockTypes.Paragraph || last.Kind!=BlockTypes.Paragraph) throw new InvalidOperationException();
        blocks[index]=Concat(first,last);
        blocks.RemoveAt(index+1);
        return page with {Blocks=blocks};
    }

    public static Block Concat(Block first,Block last)
    {
        var styles=first.Spans.Concat(last.Spans.Select(s=>s with {Start=s.Start+first.Text.Length})).ToArray();
        var links=first.References.Concat(last.References.Select(s=>s with {Start=s.Start+first.Text.Length})).ToArray();
        var urls=(first.Urls??[]).Concat((last.Urls??[]).Select(s=>s with {Start=s.Start+first.Text.Length})).ToArray();
        return first with {MarkdownSource=last.Text.Length==0?first.MarkdownSource:null,Urls=urls.Length==0?null:urls,Text=first.Text+last.Text,Styles=styles.Length==0 ? null : styles,Links=links.Length==0 ? null : links};
    }
}
