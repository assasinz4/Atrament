namespace Atrament.Core;

[Flags]
public enum StyleFlags { None=0, Bold=1, Italic=2, Underline=4, Strike=8, Highlight=16, Code=32 }

public sealed record SpanStyle(int Start, int Length, StyleFlags Style)
{
    public int End => Start + Length;
}

// Spans are disjoint, sorted and indexed by UTF-16 code unit, as in the native editor.
public static class Formatting
{
    public static void Check(Block block)
    {
        int last=0;
        foreach (var s in block.Spans)
        {
            if (s.Start<last || s.Length<=0 || s.Start>block.Text.Length-s.Length ||
                (int)s.Style is <=0 or >63 || InsidePair(block.Text,s.Start) || InsidePair(block.Text,s.End))
                throw new InvalidDataException($"Invalid formatting in {block.Id}");
            last=s.End;
        }
    }

    private static bool InsidePair(string text,int index) =>
        index>0 && index<text.Length && char.IsSurrogatePair(text,index-1);

    private static void Add(List<SpanStyle> result,int start,int end,StyleFlags style)
    {
        if (style==0 || start>=end) return;
        if (result.Count>0 && result[^1].End==start && result[^1].Style==style)
            result[^1]=result[^1] with { Length=end-result[^1].Start };
        else result.Add(new(start,end-start,style));
    }

    public static Block Toggle(this Block b,int start,int end,StyleFlags style)
    {
        if (start==end) { start=0; end=b.Text.Length; }
        if (start<0 || end>b.Text.Length || end<=start) return b;
        if (InsidePair(b.Text,start)) start--;
        if (InsidePair(b.Text,end)) end++;
        var runs=b.Spans;
        var covered=runs.Where(s=>s.Style.HasFlag(style))
            .Sum(s=>Math.Max(0,Math.Min(end,s.End)-Math.Max(start,s.Start)));
        var clear=covered==end-start;
        var edges=runs.SelectMany(s=>new[]{s.Start,s.End}).Append(start).Append(end).Distinct().Order().ToArray();
        var output=new List<SpanStyle>();
        int j=0;
        for (int i=0;i<edges.Length-1;i++)
        {
            var pos=edges[i];
            while (j<runs.Count && runs[j].End<=pos) j++;
            var flags=j<runs.Count && runs[j].Start<=pos ? runs[j].Style : StyleFlags.None;
            if (pos>=start && pos<end) flags=clear ? flags & ~style : flags | style;
            Add(output,pos,edges[i+1],flags);
        }
        return b with { MarkdownSource=null,Styles=output.Count==0 ? null : output.ToArray() };
    }

    public static Block Edit(this Block b,string text,int? editStart=null)
    {
        var old=b.Text;
        if(old==text)return b;
        if(b.MarkdownSource!=null)b=b with {MarkdownSource=null};
        if ((b.Spans.Count==0 && b.References.Count==0 && b.Urls==null)) return b with { Text=text };
        int prefix=0, suffix=0, common=Math.Min(old.Length,text.Length);
        while (prefix<common && prefix!=editStart && old[prefix]==text[prefix]) prefix++;
        if (InsidePair(old,prefix) || InsidePair(text,prefix)) prefix--;
        while (suffix<common-prefix && old[^(suffix+1)]==text[^(suffix+1)]) suffix++;
        if (InsidePair(old,old.Length-suffix) || InsidePair(text,text.Length-suffix)) suffix--;
        int delta=text.Length-old.Length, tail=old.Length-suffix;
        var output=new List<SpanStyle>();
        foreach (var s in b.Spans) Add(output,s.Start,Math.Min(prefix,s.End),s.Style);
        var anchor=tail>prefix ? prefix : Math.Max(0,prefix-1);
        var inherited=b.Spans.FirstOrDefault(s=>anchor>=s.Start && anchor<s.End);
        if (inherited!=null) Add(output,prefix,tail+delta,inherited.Style);
        foreach (var s in b.Spans) Add(output,Math.Max(s.Start,tail)+delta,s.End+delta,s.Style);
        return b with { Text=text,Styles=output.Count==0 ? null : output.ToArray(),
            Urls=b.Urls?.SelectMany(u=>(InlineLinks.Rebase([new(u.Start,u.Length,Guid.Empty)],prefix,tail,delta)??[])
                .Select(x=>new UrlSpan(x.Start,x.Length,u.Url))).ToArray(),
            Links=InlineLinks.Rebase(b.References,prefix,tail,delta) };
    }
}
