using System.Text;
using System.Text.RegularExpressions;

namespace Atrament.Core;

// Markdown is an interchange syntax. Neither the editor nor the search index needs a rendered copy.
public static class MarkdownDocument
{
    private static readonly Regex Prefix=new(@"^(?<indent>[ \t]*)(?:(?<head>#{1,6})[ \t]+|(?<quote>>)[ \t]?|(?<marker>[-+*]|\d{1,9}[.)])[ \t]+(?:(?<task>\[[ xX]\])[ \t]+)?)",RegexOptions.NonBacktracking);
    private static readonly Regex Rule=new(@"^\s*:?-{3,}:?\s*$",RegexOptions.NonBacktracking);
    private static readonly (string Open,string Close,StyleFlags Flag)[] Delimiters=[
        ("***","***",StyleFlags.Bold|StyleFlags.Italic),("___","___",StyleFlags.Bold|StyleFlags.Italic),
        ("**","**",StyleFlags.Bold),("__","__",StyleFlags.Bold),("~~","~~",StyleFlags.Strike),
        ("==","==",StyleFlags.Highlight),("<u>","</u>",StyleFlags.Underline),
        ("<strong>","</strong>",StyleFlags.Bold),("<em>","</em>",StyleFlags.Italic),
        ("<code>","</code>",StyleFlags.Code),("<del>","</del>",StyleFlags.Strike),("<mark>","</mark>",StyleFlags.Highlight),
        ("*","*",StyleFlags.Italic),("_","_",StyleFlags.Italic)];
    private const string Escapable=@"\*_~`[]()<>#=|+-!.";
    private static bool Escaped(string s,int at)
    {
        int n=0;
        while(at>0&&s[--at]=='\\')n++;
        return n%2!=0;
    }

    private sealed class Inline(string input)
    {
        readonly StringBuilder text=new();
        readonly List<SpanStyle> styles=[];
        readonly List<UrlSpan> urls=[];
        private void Add(string part,StyleFlags flags)
        {
            if(part.Length==0)return;
            if(flags!=0){
                if(styles.Count!=0&&styles[^1].End==text.Length&&styles[^1].Style==flags)
                    styles[^1]=styles[^1] with {Length=styles[^1].Length+part.Length};
                else styles.Add(new(text.Length,part.Length,flags));
            }
            text.Append(part);
        }
        private int Close(string mark,int start,int end)
        {
            for(int i=start;i<=end-mark.Length;){
                i=input.IndexOf(mark,i,end-i,StringComparison.Ordinal);
                if(i<0)return -1;
                if(i>start&&!Escaped(input,i)&&(!char.IsWhiteSpace(input[i-1])||mark.StartsWith('<')) &&
                    !(mark[0]=='_'&&i+mark.Length<end&&char.IsLetterOrDigit(input[i+mark.Length]))){
                    if(mark=="*"||mark=="_"){
                        if(i+1<end&&input[i+1]==mark[0]){i+=2;continue;}
                    }else if(mark is "**" or "__" && i+2<end&&input[i+2]==mark[0])i++;
                    return i;
                }
                i++;
            }
            return -1;
        }
        private static string Formula(string s)
        {
            foreach(var (key,glyph) in new[]{(@"\times","×"),(@"\pi","π"),(@"\sum","∑"),(@"\alpha","α"),(@"\beta","β"),(@"\infty","∞"),(@"\le","≤"),(@"\ge","≥")})
                s=s.Replace(key,glyph);
            s=Regex.Replace(s,@"\\frac\{([^{}]+)\}\{([^{}]+)\}","($1)⁄($2)");
            s=Regex.Replace(s,@"\\sqrt\{([^{}]+)\}","√($1)");
            return Regex.Replace(s,@"([\^_])([0-9])",m=>(m.Value[0]=='^'?"⁰¹²³⁴⁵⁶⁷⁸⁹":"₀₁₂₃₄₅₆₇₈₉")[m.Value[1]-'0'].ToString());
        }
        private void Read(int from,int end,StyleFlags flags,int depth,bool allowLinks)
        {
            if(depth>=12){Add(input[from..end],flags);return;}
            int plain=from;
            void Flush(int i)=>Add(input[plain..i],flags);
            for(int i=from;i<end;){
                var ch=input[i];
                if(ch=='\\'&&i+1<end&&Escapable.Contains(input[i+1])){
                    Flush(i);Add(input[(i+1)..(i+2)],flags);plain=i+=2;continue;
                }
                if(ch=='`'){
                    int n=1;while(i+n<end&&input[i+n]=='`')n++;
                    var close=input.IndexOf(input.Substring(i,n),i+n,end-i-n,StringComparison.Ordinal);
                    if(close>i+n){
                        Flush(i);var code=input[(i+n)..close];
                        if(code.StartsWith(' ')&&code.EndsWith(' ')&&code.Trim().Length>0)code=code[1..^1];
                        Add(code,flags|StyleFlags.Code);plain=i=close+n;continue;
                    }
                    i+=n;continue;
                }
                if(ch=='$' && i+1<end && !char.IsWhiteSpace(input[i+1])){
                    var close=input.IndexOf('$',i+1,end-i-1);
                    if(close>i+1 && !Escaped(input,close)&&!char.IsWhiteSpace(input[close-1])){
                        var expr=input[(i+1)..close];var formatted=Formula(expr);
                        if(expr!=formatted){
                            Flush(i);Add(formatted,flags|StyleFlags.Italic);plain=i=close+1;continue;
                        }
                    }
                }
                if(ch=='[' && allowLinks && (i==0||input[i-1]!='!')){
                    int split=input.IndexOf("](",i+1,end-i-1,StringComparison.Ordinal);
                    if(split>i+1){
                        int stop=split+2,open=1;
                        for(;stop<end;stop++){
                            if(input[stop]=='(')open++;
                            if(input[stop]==')'&&--open==0)break;
                        }
                        if(stop<end && input[(split+2)..stop] is string url && UrlSpan.Safe(url)){
                            Flush(i);int offset=text.Length;Read(i+1,split,flags,depth+1,false);
                            if(text.Length>offset)urls.Add(new(offset,text.Length-offset,url));
                            plain=i=stop+1;continue;
                        }
                    }
                }
                if(ch is '*' or '_' or '~' or '=' or '<'){
                    bool matched=false;
                    foreach(var (left,right,style) in Delimiters){
                        int start=i+left.Length;
                        if(ch!=left[0]||start>=end||!input.AsSpan(i).StartsWith(left,StringComparison.Ordinal)||
                            char.IsWhiteSpace(input[start]) && ch!='<'||ch=='_'&&i>from&&char.IsLetterOrDigit(input[i-1]))continue;
                        int stop=Close(right,start,end);
                        if(stop<0)continue;
                        Flush(i);Read(start,stop,flags|style,depth+1,allowLinks);
                        plain=i=stop+right.Length;matched=true;break;
                    }
                    if(matched)continue;
                }
                i++;
            }
            Flush(end);
        }
        public Block Parse(Block block)
        {
            Read(0,input.Length,0,0,true);
            return block with {Text=text.ToString(),Styles=styles.Count==0?null:styles.ToArray(),Urls=urls.Count==0?null:urls.ToArray()};
        }
    }

    public static bool LooksFormatted(string s)=>s.Contains("**") || s.Contains("~~") || s.Contains("](") ||
        s.Contains('`') || s.Split('\n').Any(line=>Prefix.IsMatch(line)||line.Contains("|---"));
    public static int MapCaret(string source,string plain,int offset,bool toPlain)
    {
        int i=0,j=0;
        while(i<source.Length&&j<plain.Length){
            if(toPlain&&i>=offset)return j;
            if(source[i]==plain[j]){
                if(!toPlain&&j>=offset)return i;
                j++;
            }
            i++;
        }
        return toPlain?Math.Min(j,plain.Length):source.Length;
    }
    public static Block Line(string raw)
    {
        var b=Block.New();
        var match=Prefix.Match(raw);
        if(match.Success){
            var marker=match.Groups["marker"].Value;
            var task=match.Groups["task"].Value;
            var level=match.Groups["head"].Length;
            var layout=new Presentation(Level:Math.Max(1,level),Indent:Math.Min(240,match.Groups["indent"].Value.Replace("\t","    ").Length*8),Marker:marker);
            b=b with {Kind=level!=0?BlockTypes.Heading:task!=""?BlockTypes.Task:match.Groups["quote"].Success?BlockTypes.Quote:BlockTypes.Paragraph,
                Done=task!=""&&task[1]!=' ',Layout=layout};
        }
        return new Inline(raw[match.Length..]).Parse(b);
    }
    private static string[] Cells(string s)
    {
        s=s.Trim();
        if(s.StartsWith('|'))s=s[1..];
        if(s.EndsWith('|')&&!Escaped(s,s.Length-1))s=s[..^1];
        return Regex.Split(s,@"(?<!\\)\|").Select(c=>c.Trim().Replace(@"\|","|")).ToArray();
    }
    private static string FenceFor(string text)
    {
        int max=2,n=0;foreach(var ch in text){n=ch=='`'?n+1:0;max=Math.Max(max,n);}
        return new string('`',max+1);
    }
    public static List<Block> Parse(string source,bool remember=true)
    {
        var lines=source.ReplaceLineEndings("\n").Split('\n');var result=new List<Block>();
        for(int i=0;i<lines.Length;i++){
            var raw=lines[i];var trimmed=raw.TrimStart();Block block;
            if(trimmed.Length>=3&&(trimmed.StartsWith("```")||trimmed.StartsWith("~~~"))){
                var mark=trimmed[0];int n=trimmed.TakeWhile(c=>c==mark).Count();
                int start=i;
                while(i+1<lines.Length){
                    var next=lines[i+1].Trim();
                    if(next.Length>=n&&next.All(c=>c==mark))break;
                    i++;
                }
                block=Block.New() with {Text=string.Join("\n",lines[(start+1)..(i+1)]),Layout=new(Fence:trimmed[n..].Trim())};
                if(block.Layout?.Fence=="mermaid")block=block with {Text=block.Text.Replace("-->","→")};
                if(i+1<lines.Length)i++;
                raw=string.Join("\n",lines[start..(i+1)]);
            }
            else if(raw.Contains('|')&&i+1<lines.Length&&lines[i+1].Contains('|')&&Cells(lines[i+1]) is {Length:>0} rules &&
                rules.All(s=>Rule.IsMatch(s))&&Cells(raw).Length==rules.Length){
                int start=i;
                var rows=new List<string[]>{Cells(raw)};i++;
                while(i+1<lines.Length&&lines[i+1].Contains('|'))rows.Add(Cells(lines[++i]));
                raw=string.Join("\n",lines[start..(i+1)]);
                // Formula-like strings in Markdown tables are literal input.
                if(rows.Count<=Sheet.MaxRows && rows.All(r=>r.Length<=Sheet.MaxColumns&&r.All(v=>v.Length<=2048&&!v.StartsWith('='))))
                    block=Interchange.Table(rows.ToArray());
                else block=Block.New() with {Text=raw};
            }
            else if(raw.Trim().Length==0){
                if(i==0 || i==lines.Length-1 || lines[i-1].Trim().Length!=0)continue;
                block=Block.New();
            }
            else block=Line(raw);
            if(remember && DocumentCommands.Convertible(block) && (block.Text!=raw||block.Layout!=null))
                block=block with {MarkdownSource=raw};
            result.Add(block);
        }
        if(result.Count==0)result.Add(Block.New());
        return result;
    }

    public static Block Apply(Block before,Block parsed)
    {
        var decoration=parsed.Layout??new();
        var layout=(before.Layout??new()) with {
            Level=decoration.Level,Marker=decoration.Marker,Fence=decoration.Fence,
            Indent=decoration.Marker!=""?decoration.Indent:before.Layout?.Indent??0};
        return parsed with {Id=before.Id,Layout=layout,Links=before.Edit(parsed.Text).Links};
    }

    public static Page Expand(Page page)
    {
        if(!page.Blocks.Any(b=>b.Kind==BlockTypes.Markdown))return page;
        var content=new List<Block>();
        foreach(var b in page.Blocks){
            if(b.Kind!=BlockTypes.Markdown){content.Add(b);continue;}
            var items=Parse(b.Text);
            content.Add(Apply(b,items[0]));
            // Subsequent blocks must resolve identically before the first save in every editor.
            for(int i=1;i<items.Count;i++){
                var key=System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes($"{b.Id:N}/markdown/{i}"));
                content.Add(items[i] with {Id=new Guid(key.AsSpan(0,16))});
            }
        }
        return page with {Blocks=content};
    }

    private static string Escape(string s)
    {
        var sb=new StringBuilder();
        foreach(var ch in s){if(@"\*_~`[<=".Contains(ch))sb.Append('\\');sb.Append(ch);}
        return sb.ToString();
    }
    private static string Styled(string text,StyleFlags flags,bool adjacent=false)
    {
        string s=Escape(text);
        bool tags=adjacent || char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]);
        if(flags.HasFlag(StyleFlags.Code)){
            var fence=FenceFor(text);
            if(!text.Contains('`'))fence="`";
            if(text.StartsWith('`')||text.EndsWith('`')||text.StartsWith(' ')&&text.EndsWith(' '))text=" "+text+" ";
            s=fence+text+fence;
        }
        if(flags.HasFlag(StyleFlags.Underline))s="<u>"+s+"</u>";
        if(flags.HasFlag(StyleFlags.Highlight))s=tags?"<mark>"+s+"</mark>":"=="+s+"==";
        if(flags.HasFlag(StyleFlags.Strike))s=tags?"<del>"+s+"</del>":"~~"+s+"~~";
        if(flags.HasFlag(StyleFlags.Italic))s=tags?"<em>"+s+"</em>":"*"+s+"*";
        if(flags.HasFlag(StyleFlags.Bold))s=tags?"<strong>"+s+"</strong>":"**"+s+"**";
        return s;
    }
    internal static bool MatchesSource(Block b)
    {
        if(b.MarkdownSource is not string raw)return false;
        var old=Parse(raw,false);var d=b.Layout??new();
        return old.Count==1 && old[0] is {} x && b.Text==x.Text && b.Kind==x.Kind && b.Done==x.Done &&
            b.Spans.SequenceEqual(x.Spans)&&(b.Urls??[]).SequenceEqual(x.Urls??[]) &&
            d.Level==(x.Layout?.Level??1)&&d.Marker==(x.Layout?.Marker??"")&&d.Fence==x.Layout?.Fence;
    }
    public static string Source(Block b)
    {
        if(b.Kind==BlockTypes.Sheet){
            var lines=b.Text.Split('\n').Select(line=>"| "+string.Join(" | ",line.Split('\t').Select(s=>s.Replace("|",@"\|")))+" |").ToList();
            lines.Insert(1,"| "+string.Join(" | ",b.Text.Split('\n')[0].Split('\t').Select(_=>"---"))+" |");
            return string.Join("\n",lines);
        }
        if(!DocumentCommands.Convertible(b))return b.Text;
        var d=b.Layout??new();
        if(MatchesSource(b))return b.MarkdownSource!;
        if(d.Fence!=null){var delimiter=FenceFor(b.Text);return delimiter+d.Fence+"\n"+(d.Fence=="mermaid"?b.Text.Replace("→","-->"):b.Text)+"\n"+delimiter;}
        string prefix=b.Kind switch {
            BlockTypes.Heading=>new string('#',d.Level)+" ",BlockTypes.Quote=>"> ",
            BlockTypes.Task=>(d.Marker.Length>0?d.Marker:"-")+(b.Done?" [x] ":" [ ] "),
            _=>d.Marker.Length>0?d.Marker+" ":""};
        if(d.Marker.Length>0)prefix=new string(' ',d.Indent/8)+prefix;
        var runs=Interchange.Runs(b).ToList();var output=new StringBuilder();
        for(int i=0;i<runs.Count;i++){
            var (text,style,url)=runs[i];bool adjacent=i>0&&runs[i-1].Style!=0 || i+1<runs.Count&&runs[i+1].Style!=0;
            string part=Styled(text,style,adjacent);
            if(url!=null){
                while(i+1<runs.Count&&runs[i+1].Url==url){var r=runs[++i];part+=Styled(r.Text,r.Style,true);}
                part="["+part+"]("+url+")";
            }
            output.Append(part);
        }
        if(prefix==""&&Prefix.IsMatch(output.ToString())){
            var at=0;while(at<output.Length&&char.IsWhiteSpace(output[at]))at++;
            if(at<output.Length&&char.IsDigit(output[at]))while(at<output.Length&&char.IsDigit(output[at]))at++;
            output.Insert(at,'\\');
        }
        return prefix+output;
    }
    public static string Export(Page page)=>string.Join("\n\n",page.Blocks.Where(b=>b.Kind!=BlockTypes.Query).Select(Source));
}
