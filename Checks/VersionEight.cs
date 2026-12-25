using Atrament.Core;
using System.IO.Compression;
using System.Text;

internal static class VersionEight
{
    static void Check(bool pass,string name)
    {
        if(!pass)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static byte[] Package(params (string Name,string Content)[] files)
    {
        using var bytes=new MemoryStream();
        using(var zip=new ZipArchive(bytes,ZipArchiveMode.Create,true))
            foreach(var (name,content) in files)
            {
                using var entry=zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(content));
            }
        return bytes.ToArray();
    }
    public static void Run(string dir)
    {
        var path=Path.Combine(dir,"version-eight.atrament");
        Guid stored,folder,item;
        var csv=NativeImport.Read("a.csv",Encoding.UTF8.GetBytes("Name,Count\n\"Kale, İç\",9"),false);
        Check(Sheet.Parse(csv.Content.Blocks.Single().Text)[1,0]=="Kale, İç","quoted CSV native cells");
        var rtf=NativeImport.Read("a.rtf",Encoding.ASCII.GetBytes(@"{\rtf1\ansi{\fonttbl{\f0 Serif;}}Hello {\b bold}\par \u304?zmir}"),false);
        Check(rtf.Content.Blocks[0].Text=="Hello bold" && rtf.Content.Blocks[0].Spans.Single().Style==StyleFlags.Bold &&
            rtf.Content.Blocks[1].Text=="İzmir","RTF group scope, paragraphs and Unicode");
        var odt=NativeImport.Read("a.odt",Package(("content.xml","<root><text><h>Title</h><p>One <a href='https://example.org'>Link</a></p></text></root>")),false);
        Check(odt.Content.Blocks[0].Kind=="heading" && odt.Content.Blocks[1].Urls!.Length==1,"ODT heading and hyperlink");
        var ods=NativeImport.Read("a.ods",Package(("content.xml","<root><spreadsheet><table name='S'><table-row><table-cell value='3'/><table-cell formula='of:=[.A1]*4'/></table-row></table></spreadsheet></root>")),false);
        Check(ods.Content.Blocks.Last().Text=="3\t=A1*4","ODS formula conversion");
        var xlsx=Package(
            ("xl/_rels/workbook.xml.rels","<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='s1' Target='worksheets/one.xml'/><Relationship Id='s2' Target='worksheets/two.xml'/></Relationships>"),
            ("xl/workbook.xml","<workbook xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main' xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='One' r:id='s1'/><sheet name='Two' r:id='s2'/></sheets></workbook>"),
            ("xl/styles.xml","<styleSheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><fonts><font/><font><b/><i/></font></fonts><cellXfs><xf/><xf fontId='1'/></cellXfs></styleSheet>"),
            ("xl/worksheets/one.xml","<worksheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheetData><row><c r='A1' s='1'><v>20</v></c></row></sheetData></worksheet>"),
            ("xl/worksheets/two.xml","<worksheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheetData><row><c r='A1'><f>One!A1+22</f></c></row></sheetData></worksheet>"));
        var book=NativeImport.Read("Book.xlsx",xlsx,false).Content;
        var html=NativeImport.Read("page.html",Encoding.UTF8.GetBytes("<p><i>Emphasis</i></p>"),false);
        Check(html.Content.Blocks.Single().Spans.Single().Style==StyleFlags.Italic && html.Warnings.Any(),"HTML native content and limitations");
        using(var w=Workspace.Create(path,"Trees"))
        {
            var root=w.Save(Page.New() with {Title="Folder",Folder=true});folder=root.Id;
            var a=w.Save(Page.New() with {Title="Parent",Parent=root.Id,Blocks=[Block.New().Edit("Original")]});
            var b=w.Save(Page.New() with {Title="Leaf"});item=b.Id;
            var move=w.Relocate(b.Id,a.Id,[b.Id,a.Id,root.Id]);
            Check(w.Load(b.Id).Parent==a.Id && w.Load(a.Id).Blocks[0].Text=="Original" && !w.Index().Edges().Any(),"deep nesting with independent content and no edges");
            bool failed=false;
            try{w.Relocate(root.Id,b.Id);}catch(InvalidOperationException){failed=true;}
            Check(failed && w.Load(root.Id).Parent==null,"indirect cycle rejected");
            w.ApplyTree(move);
            Check(w.Load(b.Id).Parent==null && w.List().All(x=>x.Ordering==0),"tree undo restores parent and all ranks");
            var f=new Fact(Guid.NewGuid(),"Places","",FieldType.Pages,Since:4,Until:8,Binding:new(Pages:[a.Id,b.Id]));
            var n=new Fact(Guid.NewGuid(),"Size","42",FieldType.Integer);
            var source=w.Save(Page.New() with {Title="Original",Data=Details.Empty with {Facts=[f,n],Design=new(Width:720)}});
            var state=w.Index().Project(7,null);
            Check(state.DisplayValue(state.Entries[source.Id],state.Entries[source.Id].Info.Facts[0],7,"?")=="Parent · Leaf" &&
                !state.Edges().Any() && w.References()[source.Id].SetEquals([a.Id,b.Id]) && w.Index().Project(9,null).Entries[source.Id].Info.Facts.Length==1,
                "dated multi-value property, reverse references, no inferred edges");
            var template=w.SaveTemplate(source.Id,"Model");
            var copy=w.Instantiate(template.Id,"Copy",new HashSet<Guid>(),false);
            Check(copy.Info.Design?.Width==720 && copy.Blocks[0].Id!=template.Blocks[0].Id &&
                copy.Info.Facts.All(x=>x.Binding?.Unset==true) && !w.References()[copy.Id].Any(),"blank definitions without default values or references");
            var withRefs=w.Instantiate(template.Id,"Kept",null,true);
            Check(withRefs.Info.Facts.Single(x=>x.Name=="Places").Binding!.Pages!.Length==2,"explicit reference retention");
            var q=new TableQuery(View.Pages,"Leaf");
            var results=w.Save(Page.New() with {Title="Report",Blocks=[q.AsBlock()]});
            Check(q.Rows(w,"?").Single().Id==b.Id,"live search excludes serialized query");
            w.Save(w.Load(b.Id) with {Title="Renamed"});
            Check(!TableQuery.Parse(w.Load(results.Id).Blocks[0].Text).Rows(w,"?").Any(),"embedded query reflects rename");
            var query=new TableQuery(View.Pages,"Original","Size",2,"41",true,7);
            Check(query.Rows(w,"?").Single().Id==source.Id,"shared historical property filter");
            var page=w.Import(Page.New() with {Blocks=book.Blocks},book);stored=page.Id;
            var attached=NativeImport.Read("Book.xlsx",xlsx,true).Content;
            var original=w.Import(Page.New() with {Blocks=attached.Blocks},attached);
            Check(w.ReadAsset(original.Blocks.Single()).SequenceEqual(xlsx),"attachment import retains original bytes");
        }
        Workspace.ImportCopy(path,path+".copy");
        using var independent=Workspace.Open(path+".copy");
        using var reopened=Workspace.Open(path);
        Check(reopened.Id!=independent.Id && independent.Load(stored).Blocks.Count==4,"workspace import has separate session identity and retained pages");
        var sheets=reopened.Load(stored).Blocks.Where(x=>x.Kind==BlockTypes.Sheet).ToArray();
        Check(sheets.Length==2 && new Calculation(reopened.LoadSheet).Display(sheets[1].Id,0,0)=="42" &&
            sheets[0].CellStyles!.Single().Style==(StyleFlags.Bold|StyleFlags.Italic),"XLSX styles and inter-sheet formulas after restart without source");
        Check(reopened.Load(folder).Folder && reopened.List().Single(x=>x.Id==folder).Folder && reopened.Load(item).Parent==null,"folder role persisted");
    }
}
