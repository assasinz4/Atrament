using System.Text;
using System.Security.Cryptography;
using HtmlAgilityPack;

namespace Atrament.Core;

public sealed class Fragment
{
    public List<Block> Blocks {get;}=[];
    public Dictionary<string,byte[]> Images {get;}=[];
    public Details? Metadata {get;set;}
    public void Image(byte[] bytes,string name)
    {
        if(bytes.Length==0 || bytes.Length>Workspace.MaxAssetBytes || (long)bytes.Length+Images.Values.Sum(x=>(long)x.Length)>(long)Workspace.MaxAssetBytes*2) throw new InvalidDataException();
        string hash=Convert.ToHexString(SHA256.HashData(bytes));
        Images[hash]=bytes;
        Blocks.Add(new(Guid.NewGuid(),BlockTypes.File,Path.GetFileName(name),Asset:hash));
    }
}

public sealed partial class Workspace
{
    public Page Import(Page page,Fragment fragment)
    {
        EnsureWritable();
        using var tx=db.BeginTransaction();
        foreach(var (hash,bytes) in fragment.Images)
        {
            if(bytes.Length>MaxAssetBytes || Convert.ToHexString(SHA256.HashData(bytes))!=hash)throw new InvalidDataException();
            using var cmd=Command("INSERT OR IGNORE INTO assets VALUES($h,$b)",("$h",hash),("$b",bytes));
            cmd.Transaction=tx;cmd.ExecuteNonQuery();
        }
        if (page.Data == null && fragment.Metadata != null)
            page = page with { Data = fragment.Metadata };
        var result=WritePage(page,null,tx);
        tx.Commit();return result;
    }
}

public static class Interchange
{
    public static Block Table(string[][] rows)
    {
        var sheet=new Sheet(rows.Length,rows.Max(x=>x.Length));
        for(int r=0;r<rows.Length;r++)
        for(int c=0;c<rows[r].Length;c++)
            sheet[r,c]=rows[r][c].ReplaceLineEndings(" ").Replace('\t',' ');
        return Block.New(BlockTypes.Sheet) with {Text=sheet.ToString()};
    }

    public static Sheet PasteRange(Sheet sheet,Sheet source,int row,int col)
    {
        var result=new Sheet(Math.Max(sheet.Height,row+source.Height),Math.Max(sheet.Width,col+source.Width));
        for(int r=0;r<sheet.Height;r++)
        for(int c=0;c<sheet.Width;c++)result[r,c]=sheet[r,c];
        for(int r=0;r<source.Height;r++)
        for(int c=0;c<source.Width;c++)result[row+r,col+c]=source[r,c];
        return result;
    }

    public static Block Run(Block b,string s,StyleFlags style,string? url)
    {
        if(s.Length==0)return b;
        var chunk=Block.New() with {Text=s,Styles=style==0?null:[new(0,s.Length,style)],
            Urls=url!=null && UrlSpan.Safe(url)?[new(0,s.Length,url)]:null};
        return Paragraphs.Concat(b,chunk);
    }

    public static Fragment Html(string html)
    {
        if(html.Length>Workspace.MaxAssetBytes)throw new InvalidDataException();
        var doc=new HtmlDocument {OptionMaxNestedChildNodes=128};
        doc.LoadHtml(html);
        var output=new Fragment();
        var line=Block.New();
        void Finish()
        {
            if(line.Text.Length>0)output.Blocks.Add(line);
            line=Block.New();
        }
        void Visit(HtmlNode n,StyleFlags style=0,string? link=null)
        {
            string tag=n.Name;
            if(tag is "script" or "head" or "style" or "object" or "iframe" or "#comment")return;
            if(tag=="table")
            {
                Finish();
                var rows=n.Descendants("tr").Where(x=>x.Ancestors("table").First()==n)
                    .Select(row=>row.ChildNodes.Where(c=>c.Name is "td" or "th").Select(c=>HtmlEntity.DeEntitize(c.InnerText).Trim()).ToArray())
                    .Where(r=>r.Length>0).ToArray();
                if(rows.Length>0)output.Blocks.Add(Table(rows));
                return;
            }
            if(tag=="img")
            {
                var src=n.GetAttributeValue("src","");
                if(src.StartsWith("data:image/png;base64,") || src.StartsWith("data:image/jpeg;base64,"))
                {
                    Finish();output.Image(Convert.FromBase64String(src[(src.IndexOf(',')+1)..]),src.StartsWith("data:image/png")?"image.png":"image.jpg");
                }
                return;
            }
            if(tag=="#text")
            {
                string s=HtmlEntity.DeEntitize(n.InnerText).ReplaceLineEndings(" ");
                if(!string.IsNullOrWhiteSpace(s) || line.Text.Length>0)line=Run(line,s,style,link);
                return;
            }
            if(tag=="br"){line=Run(line,"\n",style,link);return;}
            bool heading=tag is "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
            bool block=heading || tag is "p" or "div" or "li" or "blockquote";
            if(block)Finish();
            if(heading || tag=="blockquote")line=line with {Kind=heading?BlockTypes.Heading:BlockTypes.Quote,
                Layout=heading && tag!="h1"?new Presentation(Level:tag[1]-'0'):null};
            var css=n.GetAttributeValue("style","").Replace(" ","").ToLowerInvariant();
            if(tag is "b" or "strong" || css.Contains("font-weight:bold") || css.Contains("font-weight:700"))style|=StyleFlags.Bold;
            if(tag is "em" or "i" || css.Contains("font-style:italic"))style|=StyleFlags.Italic;
            if(tag=="u" || css.Contains("underline"))style|=StyleFlags.Underline;
            if(tag is "s" or "strike" or "del" || css.Contains("line-through"))style|=StyleFlags.Strike;
            if(tag=="mark" || css.Contains("background:yellow"))style|=StyleFlags.Highlight;
            if(tag=="a")link=HtmlEntity.DeEntitize(n.GetAttributeValue("href",""));
            foreach(var child in n.ChildNodes)Visit(child,style,link);
            if(block)Finish();
        }
        Visit(doc.DocumentNode);Finish();
        return output;
    }

    public static IEnumerable<(string Text,StyleFlags Style,string? Url)> Runs(Block b)
    {
        var cuts=b.Spans.SelectMany(s=>new[]{s.Start,s.End}).Concat((b.Urls??[]).SelectMany(u=>new[]{u.Start,u.End}))
            .Append(0).Append(b.Text.Length).Distinct().Order().ToArray();
        for(int i=0;i<cuts.Length-1;i++)
        {
            var at=cuts[i];
            yield return (b.Text[at..cuts[i+1]],b.Spans.FirstOrDefault(s=>s.Start<=at && s.End>at)?.Style??0,
                b.Urls?.FirstOrDefault(u=>u.Start<=at && u.End>at)?.Url);
        }
    }

    public static byte[] ClipboardHtml(Block b)
    {
        static string Escape(string s)=>System.Security.SecurityElement.Escape(s)!;
        string fragment="";
        if(b.Kind==BlockTypes.Sheet)
            fragment="<table>"+string.Concat(b.Text.Split('\n').Select(row=>"<tr>"+string.Concat(row.Split('\t').Select(c=>"<td>"+Escape(c)+"</td>"))+"</tr>"))+"</table>";
        else foreach(var (text,style,url) in Runs(b))
        {
            var s=Escape(text).ReplaceLineEndings("<br>");
            foreach(var (flag,tag) in new[]{(StyleFlags.Bold,"b"),(StyleFlags.Italic,"i"),(StyleFlags.Strike,"s"),(StyleFlags.Underline,"u"),(StyleFlags.Highlight,"mark")})
                if(style.HasFlag(flag))s=$"<{tag}>{s}</{tag}>";
            fragment+=url==null?s:$"<a href=\"{Escape(url)}\">{s}</a>";
        }
        if(!OperatingSystem.IsWindows())return Encoding.UTF8.GetBytes(fragment);
        const string head="<html><body><!--StartFragment-->",tail="<!--EndFragment--></body></html>";
        static string Header(int a,int b,int c,int d)=>$"Version:1.0\r\nStartHTML:{a:D10}\r\nEndHTML:{b:D10}\r\nStartFragment:{c:D10}\r\nEndFragment:{d:D10}\r\n";
        int first=Header(0,0,0,0).Length,start=first+head.Length,end=start+Encoding.UTF8.GetByteCount(fragment);
        return Encoding.UTF8.GetBytes(Header(first,end+tail.Length,start,end)+head+fragment+tail);
    }
}
