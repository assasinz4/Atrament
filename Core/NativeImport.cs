using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Xml;
using System.IO.Compression;
using Microsoft.VisualBasic.FileIO;

namespace Atrament.Core;

public record Conversion(Fragment Content,List<string> Warnings);

public static class NativeImport
{
    public static Conversion Read(string filename,byte[] bytes,bool attachment)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytes.Length,Workspace.MaxAssetBytes);
        var result=new Fragment();
        var warnings=new List<string>();
        var ext=Path.GetExtension(filename).ToLowerInvariant();
        string Text()
        {
            using var reader=new StreamReader(new MemoryStream(bytes),new UTF8Encoding(false,true),true);
            return reader.ReadToEnd();
        }
        if(attachment)result.Image(bytes,Path.GetFileName(filename));
        else switch(ext)
        {
            case ".docx":case ".xlsx":case ".md":case ".markdown":case ".txt":
                result=Office.Read(ext,bytes);
                if(ext==".docx")warnings.Add("wordLimits");
                if(ext==".xlsx")warnings.Add("excelLimits");
                break;
            case ".html":case ".htm":
                result=Interchange.Html(Text());warnings.Add("htmlLimits");break;
            case ".rtf":result=RichText(bytes);warnings.Add("rtfLimits");break;
            case ".odt":case ".ods":
                result=OpenDocument(bytes,ext==".ods");warnings.Add(ext==".ods"?"excelLimits":"wordLimits");break;
            case ".csv":
                var text=Text();
                var head=text.Split('\n',2)[0];
                char delimiter=new[]{',',';','\t'}.OrderByDescending(c=>head.Count(a=>a==c)).First();
                using(var parser=new TextFieldParser(new StringReader(text)) {HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false})
                {
                    parser.SetDelimiters(delimiter.ToString());
                    var rows=new List<string[]>();
                    while(!parser.EndOfData)
                    {
                        var row=parser.ReadFields()!;
                        if(rows.Count==Sheet.MaxRows || row.Length>Sheet.MaxColumns)throw new InvalidDataException($"{Sheet.MaxRows} × {Sheet.MaxColumns}");
                        rows.Add(row);
                    }
                    if(rows.Any(row=>row.Any(cell=>cell.IndexOfAny(['\r','\n','\t'])>=0)))warnings.Add("singleLine");
                    if(rows.Count>0)result.Blocks.Add(Interchange.Table(rows.ToArray()));
                }
                break;
            case ".png":case ".jpg":case ".jpeg":case ".webp":case ".pdf":
                result.Image(bytes,filename);warnings.Add("mediaLimits");break;
            default:throw new NotSupportedException(ext);
        }
        if(result.Blocks.Count==0)throw new InvalidDataException("No editable content");
        foreach(var block in result.Blocks)BlockTypes.Validate(block);
        var sheets=result.Blocks.Where(b=>b.Kind==BlockTypes.Sheet).ToDictionary(b=>b.Id,b=>Sheet.Parse(b.Text));
        var calc=new Calculation(id=>sheets.GetValueOrDefault(id));
        foreach(var (id,sheet) in sheets)
            for(int r=0;r<sheet.Height;r++)for(int c=0;c<sheet.Width;c++)
                if(sheet[r,c].StartsWith('=') && calc.Display(id,r,c).StartsWith('#') && warnings.Count<16)
                    warnings.Add(Sheet.Address(r,c)+" "+calc.Display(id,r,c));
        return new(result,warnings);
    }

    private static Fragment RichText(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var raw=Encoding.Latin1.GetString(bytes);
        if(!raw.StartsWith(@"{\rtf"))throw new InvalidDataException("RTF");
        var output=new Fragment();
        var stack=new Stack<(StyleFlags,bool,int)>();
        var encoding=Encoding.GetEncoding(1252);
        var b=Block.New();
        var style=StyleFlags.None;
        bool hidden=false;
        int skip=0,uc=1;
        var chunk=new StringBuilder();
        void Flush()
        {
            if(chunk.Length>0)b=Interchange.Run(b,chunk.ToString(),style,null);
            chunk.Clear();
        }
        void Emit(char ch)
        {
            if(skip>0){skip--;return;}
            if(!hidden)chunk.Append(ch);
        }
        for(int i=0;i<raw.Length;)
        {
            char ch=raw[i++];
            if(ch is '\n' or '\r')continue;
            if(ch=='{'){Flush();stack.Push((style,hidden,uc));continue;}
            if(ch=='}'){Flush();(style,hidden,uc)=stack.Pop();continue;}
            if(ch!='\\'){Emit(ch<128?ch:encoding.GetChars([(byte)ch])[0]);continue;}
            if(i==raw.Length)break;
            if(raw[i]=='\'')
            {
                Emit(encoding.GetChars([Convert.ToByte(raw.Substring(i+1,2),16)])[0]);i+=3;continue;
            }
            if(!char.IsAsciiLetter(raw[i]))
            {
                char symbol=raw[i++];
                if(symbol=='*')hidden=true;
                if(symbol is '\\' or '{' or '}')Emit(symbol);
                if(symbol=='~')Emit(' ');
                continue;
            }
            int begin=i;
            while(i<raw.Length && char.IsAsciiLetter(raw[i]))i++;
            var key=raw[begin..i];
            begin=i;
            if(i<raw.Length && raw[i]=='-')i++;
            while(i<raw.Length && char.IsAsciiDigit(raw[i]))i++;
            var number=begin==i?1:int.Parse(raw[begin..i],System.Globalization.CultureInfo.InvariantCulture);
            if(i<raw.Length && raw[i]==' ')i++;
            if(key=="bin"){if(number<0 || number>raw.Length-i)throw new InvalidDataException();i+=number;continue;}
            if(hidden)continue;
            if(key is "fonttbl" or "colortbl" or "stylesheet" or "pict" or "info" or "object" or "header" or "footer" or "fldinst"){hidden=true;continue;}
            if(key=="ansicpg")encoding=Encoding.GetEncoding(number);
            if(key=="uc")uc=Math.Clamp(number,0,8);
            if(key=="u"){chunk.Append(unchecked((char)number));skip=uc;}
            if(key=="tab")Emit('\t');
            if(key=="line")Emit('\n');
            if(key=="par"){Flush();output.Blocks.Add(b);b=Block.New();}
            if(key=="plain"){Flush();style=0;}
            var flag=key switch {"b"=>StyleFlags.Bold,"i"=>StyleFlags.Italic,"ul" or "ulnone"=>StyleFlags.Underline,
                "strike"=>StyleFlags.Strike,"highlight"=>StyleFlags.Highlight,_=>StyleFlags.None};
            if(flag!=0){Flush();style=number==0 || key=="ulnone"?style&~flag:style|flag;}
        }
        if(stack.Count>0)throw new InvalidDataException("Incomplete RTF");
        Flush();if(b.Text.Length>0)output.Blocks.Add(b);
        return output;
    }

    private static Fragment OpenDocument(byte[] bytes,bool spreadsheet)
    {
        using var archive=new ZipArchive(new MemoryStream(bytes));
        if(archive.Entries.Count>4096 || archive.Entries.Sum(e=>e.Length)>64*1024*1024)throw new InvalidDataException("Archive limit");
        using var xml=(archive.GetEntry("content.xml")??throw new InvalidDataException()).Open();
        using var reader=XmlReader.Create(xml,new XmlReaderSettings {XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=16000000});
        var doc=XElement.Load(reader,LoadOptions.PreserveWhitespace);
        static string? Attr(XElement node,string name)=>node.Attributes().FirstOrDefault(a=>a.Name.LocalName==name)?.Value;
        var styles=new Dictionary<string,StyleFlags>();
        foreach(var st in doc.Descendants().Where(x=>x.Name.LocalName=="style"))
        {
            var props=st.Descendants().FirstOrDefault(x=>x.Name.LocalName=="text-properties");
            if(props!=null)styles[Attr(st,"name")??""]=(Attr(props,"font-weight")=="bold"?StyleFlags.Bold:0)|
                (Attr(props,"font-style")=="italic"?StyleFlags.Italic:0)|(Attr(props,"text-underline-style")=="solid"?StyleFlags.Underline:0);
        }
        var output=new Fragment();
        var body=doc.Descendants().First(n=>n.Name.LocalName==(spreadsheet?"spreadsheet":"text"));
        foreach(var n in body.Descendants().Where(x=>x.Name.LocalName is "p" or "h" or "table" && !x.Ancestors().Any(a=>a.Name.LocalName=="table")))
        {
            if(n.Name.LocalName=="table")
            {
                if(spreadsheet)output.Blocks.Add(Block.New(BlockTypes.Heading).Edit(Attr(n,"name")??""));
                var rows=new List<string[]>();
                foreach(var row in n.Descendants().Where(e=>e.Name.LocalName=="table-row"))
                {
                    var values=new List<string>();int column=0;
                    foreach(var cell in row.Elements().Where(c=>c.Name.LocalName is "table-cell" or "covered-table-cell"))
                    {
                        var value=Attr(cell,"value")??cell.Value;
                        if(Attr(cell,"formula") is string formula)value=Regex.Replace(formula.Replace("of:=","=").Replace(';',','),@"\[\.([A-Z]+\d+)(?::\.([A-Z]+\d+))?\]",
                            m=>m.Groups[2].Success?m.Groups[1].Value+":"+m.Groups[2].Value:m.Groups[1].Value);
                        int repeat=int.Parse(Attr(cell,"number-columns-repeated")??"1");
                        if(repeat<1)throw new InvalidDataException();
                        column=checked(column+repeat);
                        if(value=="")continue;
                        if(column>Sheet.MaxColumns)throw new InvalidDataException("26 columns");
                        while(values.Count<column-repeat)values.Add("");
                        values.AddRange(Enumerable.Repeat(value,repeat));
                    }
                    int copies=int.Parse(Attr(row,"number-rows-repeated")??"1");
                    if(copies<1)throw new InvalidDataException();
                    if(values.Count==0 && copies>Sheet.MaxRows-rows.Count)continue;
                    if(copies>Sheet.MaxRows-rows.Count)throw new InvalidDataException($"{Sheet.MaxRows} rows");
                    for(int i=0;i<copies;i++)rows.Add(values.Count==0?[""]:values.ToArray());
                }
                if(rows.Count>0)output.Blocks.Add(Interchange.Table(rows.ToArray()));
                continue;
            }
            var b=Block.New(n.Name.LocalName=="h"?BlockTypes.Heading:BlockTypes.Paragraph);
            foreach(var node in n.DescendantNodes())
            {
                string? text=node is XText plain?plain.Value:node is XElement tag?tag.Name.LocalName switch
                    {"s"=>new string(' ',Math.Clamp(int.Parse(Attr(tag,"c")??"1"),1,2048)),"line-break"=>"\n","tab"=>"\t",_=>null}:null;
                if(text==null)continue;
                var flags=node.Ancestors().Aggregate(StyleFlags.None,(s,e)=>s|styles.GetValueOrDefault(Attr(e,"style-name")??""));
                var link=node.Ancestors().FirstOrDefault(x=>x.Name.LocalName=="a");
                b=Interchange.Run(b,text,flags,link==null?null:Attr(link,"href"));
            }
            output.Blocks.Add(b);
            foreach(var image in n.Descendants().Where(n=>n.Name.LocalName=="image"))
                if(Attr(image,"href") is string path && archive.GetEntry(path) is {} entry && entry.Length<=Workspace.MaxAssetBytes)
                {
                    using var input=entry.Open();
                    var data=new byte[entry.Length];input.ReadExactly(data);output.Image(data,entry.Name);
                }
        }
        return output;
    }
}
