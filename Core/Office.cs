using System.IO.Compression;
using System.Xml.Linq;
using System.Xml;
using System.Text;
using System.Globalization;

namespace Atrament.Core;

public static class Office
{
    private static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace X="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace T="http://schemas.openxmlformats.org/package/2006/content-types";

    public static Fragment Read(string extension,byte[] bytes)
    {
        var result=new Fragment();
        if(extension is ".txt" or ".md" or ".markdown")
        {
            using var stream=new StreamReader(new MemoryStream(bytes),new UTF8Encoding(false,true),true);
            var text=stream.ReadToEnd();
            if(extension==".txt")foreach(var line in text.ReplaceLineEndings("\n").Split('\n'))result.Blocks.Add(Block.New() with {Text=line});
            else
            {
                var parsed = HubInterchange.ParseMarkdownWithFrontmatter(text);
                result.Metadata = parsed.Frontmatter;
                result.Blocks.AddRange(parsed.Blocks);
            }
            return result;
        }
        using var zip=new ZipArchive(new MemoryStream(bytes));
        if(zip.Entries.Count>4096 || zip.Entries.Sum(e=>e.Length)>64*1024*1024)throw new InvalidDataException("Office archive too large");
        XElement ReadXml(string name)
        {
            using var stream=(zip.GetEntry(name)??throw new InvalidDataException(name)).Open();
            using var reader=XmlReader.Create(stream,new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000});
            return XElement.Load(reader);
        }
        Dictionary<string,string> Relations(string file)=>zip.GetEntry(file)==null ? [] :
            ReadXml(file).Elements(P+"Relationship").ToDictionary(n=>n.Attribute("Id")!.Value,n=>n.Attribute("Target")!.Value);
        if(extension==".docx")
        {
            var rels=Relations("word/_rels/document.xml.rels");
            var body=ReadXml("word/document.xml").Element(W+"body")??throw new InvalidDataException();
            var notes=zip.GetEntry("word/footnotes.xml")==null?new Dictionary<string,string>():
                ReadXml("word/footnotes.xml").Elements(W+"footnote").Where(x=>x.Attribute(W+"id")!=null)
                .ToDictionary(x=>x.Attribute(W+"id")!.Value,x=>string.Concat(x.Descendants(W+"t").Select(y=>y.Value)));
            foreach(var node in body.Elements())
            {
                if(node.Name==W+"tbl")
                {
                    result.Blocks.Add(Interchange.Table(node.Elements(W+"tr").Select(row=>row.Elements(W+"tc")
                        .Select(cell=>string.Concat(cell.Descendants(W+"t").Select(x=>x.Value))).ToArray()).ToArray()));
                    continue;
                }
                if(node.Name!=W+"p")continue;
                var style=(string?)node.Element(W+"pPr")?.Element(W+"pStyle")?.Attribute(W+"val");
                var b=Block.New(style?.StartsWith("Heading")==true?BlockTypes.Heading:style=="Quote"?BlockTypes.Quote:BlockTypes.Paragraph);
                if(b.Kind==BlockTypes.Heading && int.TryParse(style![7..],out var level) && level is >=2 and <=6)b=b with {Layout=new(Level:level)};
                if(node.Descendants(W+"footnoteReference").FirstOrDefault()?.Attribute(W+"id")?.Value is string number && notes.TryGetValue(number,out var note))
                    b=b with {Layout=(b.Layout??new()) with {Note=note}};
                foreach(var run in node.Descendants(W+"r"))
                {
                    bool Has(string key)=>run.Element(W+"rPr")?.Element(W+key) is XElement e && (string?)e.Attribute(W+"val") is not ("0" or "false" or "none");
                    var flags=(Has("b")?StyleFlags.Bold:0)|(Has("i")?StyleFlags.Italic:0)|(Has("u")?StyleFlags.Underline:0)|
                        (Has("strike")?StyleFlags.Strike:0)|(Has("highlight")?StyleFlags.Highlight:0);
                    var url=rels.GetValueOrDefault((string?)run.Ancestors(W+"hyperlink").FirstOrDefault()?.Attribute(R+"id")??"");
                    var value=string.Concat(run.Elements().Select(e=>e.Name.LocalName switch {"t"=>e.Value,"br" or "cr"=>"\n","tab"=>"\t",_=>""}));
                    b=Interchange.Run(b,value,flags,url);
                }
                result.Blocks.Add(b);
                foreach(var embed in node.Descendants().Attributes(R+"embed"))
                {
                    if(!rels.TryGetValue(embed.Value,out var path) || zip.GetEntry(path.StartsWith('/')?path[1..]:"word/"+path) is not { } entry)continue;
                    if(entry.Length>Workspace.MaxAssetBytes)throw new InvalidDataException();
                    using var image=entry.Open();
                    var data=new byte[entry.Length];image.ReadExactly(data);result.Image(data,entry.Name);
                }
            }
        }
        else if(extension==".xlsx")
        {
            var styles=zip.GetEntry("xl/styles.xml")==null?null:ReadXml("xl/styles.xml");
            var fonts=styles?.Element(X+"fonts")?.Elements(X+"font").Select(font=>
                (font.Element(X+"b")!=null?StyleFlags.Bold:0)|(font.Element(X+"i")!=null?StyleFlags.Italic:0)|
                (font.Element(X+"u")!=null?StyleFlags.Underline:0)|(font.Element(X+"strike")!=null?StyleFlags.Strike:0)).ToArray()??[];
            var formats=styles?.Element(X+"cellXfs")?.Elements(X+"xf").Select(x=>
                fonts.ElementAtOrDefault((int?)x.Attribute("fontId")??0)|((int?)x.Attribute("fillId")>1?StyleFlags.Highlight:0)).ToArray()??[];
            var rels=Relations("xl/_rels/workbook.xml.rels");
            string[] strings=zip.GetEntry("xl/sharedStrings.xml")==null?[]:ReadXml("xl/sharedStrings.xml")
                .Elements(X+"si").Select(s=>string.Concat(s.Descendants(X+"t").Select(e=>e.Value))).ToArray();
            var sheets=ReadXml("xl/workbook.xml").Descendants(X+"sheet").ToArray();
            var ids=sheets.ToDictionary(s=>s.Attribute("name")!.Value,_=>Guid.NewGuid(),StringComparer.OrdinalIgnoreCase);
            foreach(var sheet in sheets)
            {
                var cellStyles=new List<CellStyle>();
                var path=rels[sheet.Attribute(R+"id")!.Value];
                var cells=new Dictionary<(int,int),string>();
                foreach(var cell in ReadXml(path.StartsWith('/')?path[1..]:"xl/"+path).Descendants(X+"c"))
                {
                    var a=cell.Attribute("r")!.Value;
                    var v=cell.Element(X+"v")?.Value??"";
                    var value=cell.Element(X+"f") is { } f && f.Value!=""?"="+f.Value:(string?)cell.Attribute("t") switch
                    {
                        "s"=>strings[int.Parse(v,CultureInfo.InvariantCulture)],
                        "inlineStr"=>string.Concat(cell.Descendants(X+"t").Select(e=>e.Value)),
                        _=>v
                    };
                    if(value.Length==0)continue;
                    if(cell.Element(X+"f")!=null)
                        value=System.Text.RegularExpressions.Regex.Replace(value.Replace("$",""),@"(?:'([^']+)'|([\w]+))!([A-Z][1-9][0-9]*)\b",
                            m=>ids.TryGetValue(m.Groups[1].Value+m.Groups[2].Value,out var dest)?$"[{dest}]!{m.Groups[3].Value}":m.Value);
                    if(a.Length<2 || a[0]<'A' || a[0]>'Z' || !int.TryParse(a[1..],out var row) || row<1 || row>Sheet.MaxRows)
                        throw new InvalidDataException($"Table limit {Sheet.MaxRows} × {Sheet.MaxColumns}");
                    cells[(row-1,a[0]-'A')]=value.ReplaceLineEndings(" ").Replace('\t',' ');
                    var style=formats.ElementAtOrDefault((int?)cell.Attribute("s")??0);
                    if(style!=0)cellStyles.Add(new(row-1,a[0]-'A',style));
                }
                var grid=cells.Count==0?new Sheet():new Sheet(cells.Keys.Max(x=>x.Item1)+1,cells.Keys.Max(x=>x.Item2)+1);
                foreach(var ((r,c),s) in cells) grid[r,c]=s;
                result.Blocks.Add(Block.New(BlockTypes.Heading) with {Text=(string?)sheet.Attribute("name")??""});
                result.Blocks.Add(new(ids[sheet.Attribute("name")!.Value],BlockTypes.Sheet,grid.ToString(),CellStyles:cellStyles.Count==0?null:cellStyles.ToArray()));
            }
        }
        else throw new NotSupportedException(extension);
        return result;
    }

    public static byte[] Write(string extension,Page page)
    {
        if(extension is ".md" or ".markdown")return Encoding.UTF8.GetBytes(MarkdownDocument.Export(page));
        if(extension==".txt")
            return Encoding.UTF8.GetBytes(string.Join("\n",page.Blocks.Where(b=>b.Kind!=BlockTypes.Query).Select(b=>b.Text)));
        if(extension is not (".docx" or ".xlsx"))throw new NotSupportedException(extension);
        using var output=new MemoryStream();
        using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true))
        {
            void Save(string name,XElement root)
            {
                using var stream=zip.CreateEntry(name).Open();
                root.Save(stream,SaveOptions.DisableFormatting);
            }
            var types=new XElement(T+"Types",new XElement(T+"Default",new XAttribute("Extension","rels"),
                new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(T+"Default",new XAttribute("Extension","xml"),new XAttribute("ContentType","application/xml")));
            void Part(string name,string type,XElement root)
            {
                types.Add(new XElement(T+"Override",new XAttribute("PartName","/"+name),
                    new XAttribute("ContentType","application/vnd.openxmlformats-officedocument."+type+"+xml")));
                Save(name,root);
            }
            static XElement Rel(string id,string type,string path)=>new(P+"Relationship",new XAttribute("Id",id),
                new XAttribute("Type",R.NamespaceName+"/"+type),new XAttribute("Target",path));
            bool word=extension==".docx";
            var main=word?"word/document.xml":"xl/workbook.xml";
            Save("_rels/.rels",new XElement(P+"Relationships",Rel("rId1","officeDocument",main)));
            var relationships=new XElement(P+"Relationships");
            int seq=0;
            if(word)
            {
                var body=new XElement(W+"body");
                var notes=new XElement(W+"footnotes");
                int noteNumber=0;
                foreach(var b in page.Blocks.Where(b=>b.Kind!=BlockTypes.Query))
                {
                    if(b.Kind==BlockTypes.Sheet)
                    {
                        body.Add(new XElement(W+"tbl",b.Text.Split('\n').Select(row=>new XElement(W+"tr",row.Split('\t')
                            .Select(s=>new XElement(W+"tc",new XElement(W+"p",new XElement(W+"r",new XElement(W+"t",s)))))))));
                        continue;
                    }
                    var p=new XElement(W+"p");
                    if(b.Kind is BlockTypes.Heading or BlockTypes.Quote)
                        p.Add(new XElement(W+"pPr",new XElement(W+"pStyle",new XAttribute(W+"val",b.Kind==BlockTypes.Heading?"Heading"+(b.Layout?.Level??1):"Quote"))));
                    if(b.Layout is {} layout){
                        var props=p.Element(W+"pPr")??new XElement(W+"pPr");
                        if(props.Parent==null)p.Add(props);
                        props.Add(new XElement(W+"spacing",new XAttribute(W+"after",layout.After*15),new XAttribute(W+"line",layout.Leading*24/10),new XAttribute(W+"lineRule","auto")),
                            new XElement(W+"ind",new XAttribute(W+"left",layout.Indent*15)),
                            new XElement(W+"jc",new XAttribute(W+"val",new[]{"left","center","right","both"}[layout.Align])));
                    }
                    foreach(var (text,style,url) in Interchange.Runs(b))
                    {
                        var props=new XElement(W+"rPr");
                        foreach(var (flag,key) in new[]{(StyleFlags.Bold,"b"),(StyleFlags.Italic,"i"),(StyleFlags.Strike,"strike"),
                            (StyleFlags.Underline,"u"),(StyleFlags.Highlight,"highlight")})
                            if(style.HasFlag(flag))props.Add(new XElement(W+key,new XAttribute(W+"val",key=="u"?"single":key=="highlight"?"yellow":"1")));
                        var run=new XElement(W+"r",props);
                        int line=0;
                        foreach(var s in text.ReplaceLineEndings("\n").Split('\n'))
                        {
                            if(line++>0)run.Add(new XElement(W+"br"));
                            run.Add(new XElement(W+"t",new XAttribute(XNamespace.Xml+"space","preserve"),s));
                        }
                        if(url==null)p.Add(run);
                        else
                        {
                            var id="rId"+(++seq);
                            var rel=Rel(id,"hyperlink",url);rel.Add(new XAttribute("TargetMode","External"));relationships.Add(rel);
                            p.Add(new XElement(W+"hyperlink",new XAttribute(R+"id",id),run));
                        }
                    }
                    if(b.Layout?.Note is {Length:>0} foot){
                        noteNumber++;
                        p.Add(new XElement(W+"r",new XElement(W+"rPr",new XElement(W+"vertAlign",new XAttribute(W+"val","superscript"))),
                            new XElement(W+"footnoteReference",new XAttribute(W+"id",noteNumber))));
                        notes.Add(new XElement(W+"footnote",new XAttribute(W+"id",noteNumber),new XElement(W+"p",
                            new XElement(W+"r",new XElement(W+"footnoteRef")),new XElement(W+"r",new XElement(W+"t",foot)))));
                    }
                    body.Add(p);
                }
                if(noteNumber>0){
                    relationships.Add(Rel("rId"+(++seq),"footnotes","footnotes.xml"));
                    Part("word/footnotes.xml","wordprocessingml.footnotes",notes);
                }
                if(page.Info.Design is {} design){
                    var section=new XElement(W+"sectPr");
                    foreach(var (kind,tag,value) in new[]{("header","hdr",design.Header),("footer","ftr",design.Footer)}){
                        if(string.IsNullOrEmpty(value))continue;
                        string id="rId"+(++seq),file=kind+"1.xml";
                        relationships.Add(Rel(id,kind,file));
                        Part("word/"+file,"wordprocessingml."+kind,new XElement(W+tag,new XElement(W+"p",new XElement(W+"r",new XElement(W+"t",value)))));
                        section.Add(new XElement(W+(kind+"Reference"),new XAttribute(W+"type","default"),new XAttribute(R+"id",id)));
                    }
                    var (width,height)=design.PaperSize switch {"Letter"=>(12240,15840),"A5"=>(8391,11906),_=>(11906,16838)};
                    section.Add(new XElement(W+"pgSz",new XAttribute(W+"w",width),new XAttribute(W+"h",height)));body.Add(section);
                }
                Part(main,"wordprocessingml.document.main",new XElement(W+"document",new XAttribute(XNamespace.Xmlns+"w",W.NamespaceName),body));
            }
            else
            {
                var sheets=new XElement(X+"sheets");
                foreach(var b in page.Blocks.Where(b=>b.Kind==BlockTypes.Sheet))
                {
                    string id="rId"+(++seq),path="worksheets/sheet"+seq+".xml";
                    sheets.Add(new XElement(X+"sheet",new XAttribute("name","Sheet"+seq),new XAttribute("sheetId",seq),new XAttribute(R+"id",id)));
                    relationships.Add(Rel(id,"worksheet",path));
                    var data=new XElement(X+"sheetData");
                    var sheet=Sheet.Parse(b.Text);
                    for(int r=0;r<sheet.Height;r++)
                    {
                        var row=new XElement(X+"row",new XAttribute("r",r+1));
                        for(int c=0;c<sheet.Width;c++)
                        {
                            string v=sheet[r,c];
                            var cell=new XElement(X+"c",new XAttribute("r",Sheet.Address(r,c)));
                            if(v.StartsWith('=') && !v.Contains('['))cell.Add(new XElement(X+"f",v[1..]));
                            else if(decimal.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var n) && n.ToString(CultureInfo.InvariantCulture)==v)
                                cell.Add(new XElement(X+"v",v));
                            else cell.Add(new XAttribute("t","inlineStr"),new XElement(X+"is",new XElement(X+"t",new XAttribute(XNamespace.Xml+"space","preserve"),v)));
                            row.Add(cell);
                        }
                        data.Add(row);
                    }
                    Part("xl/"+path,"spreadsheetml.worksheet",new XElement(X+"worksheet",data));
                }
                if(seq==0)throw new InvalidDataException("No tables");
                Part(main,"spreadsheetml.sheet.main",new XElement(X+"workbook",sheets));
            }
            Save(word?"word/_rels/document.xml.rels":"xl/_rels/workbook.xml.rels",relationships);
            Save("[Content_Types].xml",types);
        }
        return output.ToArray();
    }
}
