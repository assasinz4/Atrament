using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Atrament.Core;

public static class BookExport
{
    public static void Write(string path,IEnumerable<Page> selected,string name,string language,bool epub)
    {
        var pages=selected.Where(p=>!p.Trashed).OrderBy(p=>p.Info.World?.Order??0).ThenBy(p=>p.Title).ToList();
        if (pages.Count==0) throw new InvalidOperationException();
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
            using (var zip=new ZipArchive(output,ZipArchiveMode.Create))
            {
                void Add(string key,string content,CompressionLevel level=CompressionLevel.Optimal)
                {
                    using var entry=zip.CreateEntry(key,level).Open();
                    entry.Write(Encoding.UTF8.GetBytes(content));
                }
                if (!epub)
                {
                    foreach (var p in pages)
                        Add($"{p.Id}.txt",p.Title+"\n\n"+string.Join("\n\n",p.Blocks.Where(b=>b.Kind!=BlockTypes.Query).Select(b=>b.Kind switch
                        {
                            BlockTypes.Task=>(b.Done?"[x] ":"[ ] ")+b.Text,
                            BlockTypes.File=>"["+b.Text+"]",
                            _=>b.Text
                        })));
                }
                else
                {
                    Add("mimetype","application/epub+zip",CompressionLevel.NoCompression);
                    Add("META-INF/container.xml","""
                        <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
                        <rootfiles><rootfile full-path="book/content.opf" media-type="application/oebps-package+xml"/></rootfiles></container>
                        """);
                    XNamespace opf="http://www.idpf.org/2007/opf";
                    XNamespace dc="http://purl.org/dc/elements/1.1/";
                    XNamespace html="http://www.w3.org/1999/xhtml";
                    XNamespace ops="http://www.idpf.org/2007/ops";
                    var manifest=new XElement(opf+"manifest");
                    var spine=new XElement(opf+"spine");
                    var toc=new XElement(html+"ol");
                    void Chapter(string id,string title,XElement body,bool nav=false)
                    {
                        var file=id+".xhtml";
                        var doc=new XElement(html+"html",new XAttribute(XNamespace.Xmlns+"epub",ops),
                            new XAttribute(XNamespace.Xml+"lang",language),
                            new XElement(html+"head",new XElement(html+"title",title)),body);
                        Add("book/"+file,doc.ToString());
                        var item=new XElement(opf+"item",new XAttribute("id",id),new XAttribute("href",file),
                            new XAttribute("media-type","application/xhtml+xml"));
                        if (nav) item.Add(new XAttribute("properties","nav"));
                        else
                        {
                            spine.Add(new XElement(opf+"itemref",new XAttribute("idref",id)));
                            toc.Add(new XElement(html+"li",new XElement(html+"a",new XAttribute("href",file),title)));
                        }
                        manifest.Add(item);
                    }
                    foreach(var p in pages)
                    {
                        var title=string.IsNullOrWhiteSpace(p.Title) ? "§ "+(spine.Elements().Count()+1) : p.Title;
                        var body=new XElement(html+"body",new XElement(html+"h1",title));
                        if (p.Info.Design?.Rtl==true) body.SetAttributeValue("dir","rtl");
                        foreach(var b in p.Blocks.Where(b=>b.Kind!=BlockTypes.Query))
                        {
                            var tag=b.Kind switch {BlockTypes.Heading=>"h2",BlockTypes.Quote=>"blockquote",
                                BlockTypes.Markdown or BlockTypes.Sheet=>"pre",_=>"p"};
                            var text=b.Kind==BlockTypes.Task ? (b.Done?"☑ ":"☐ ")+b.Text : b.Text;
                            var node=new XElement(html+tag);
                            if (tag=="pre") node.Value=text;
                            else foreach(var line in text.ReplaceLineEndings("\n").Split('\n'))
                            {
                                if (!node.IsEmpty) node.Add(new XElement(html+"br"));
                                node.Add(new XText(line));
                            }
                            body.Add(node);
                        }
                        Chapter("p"+p.Id.ToString("N"),title,body);
                    }
                    Chapter("nav",name,new XElement(html+"body",new XElement(html+"nav",new XAttribute(ops+"type","toc"),
                        new XElement(html+"h1",name),toc)),true);
                    var metadata=new XElement(opf+"metadata",new XAttribute(XNamespace.Xmlns+"dc",dc),
                        new XElement(dc+"identifier",new XAttribute("id","uid"),"urn:uuid:"+Guid.NewGuid()),
                        new XElement(dc+"language",language),new XElement(dc+"title",name),
                        new XElement(opf+"meta",new XAttribute("property","dcterms:modified"),DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")));
                    Add("book/content.opf",new XElement(opf+"package",new XAttribute("version","3.0"),
                        new XAttribute("unique-identifier","uid"),metadata,manifest,spine).ToString());
                }
            }
            File.Move(tmp,path,false);
        }
        finally {if(File.Exists(tmp)) File.Delete(tmp);}
    }
}
