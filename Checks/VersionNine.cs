using Atrament.Core;
using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Text;

internal static class VersionNine
{
    public static void Run(string dir)
    {
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS 0.9 "+name);}
        var html=Interchange.Html("<h4>Kulp</h4><p><strong>Öykü</strong></p><script>ignored</script>");
        Check(html.Blocks.Count==2&&html.Blocks[0].Layout?.Level==4&&html.Blocks[1].Spans.Single().Style==StyleFlags.Bold,"clip keeps heading levels and emphasis, skips scripts");
        var path=Path.Combine(dir,"v10.atrament");
        var id=Guid.NewGuid();var bid=Guid.NewGuid();
        using(var db=new SqliteConnection($"Data Source={path};Pooling=False")){
            db.Open();using var cmd=db.CreateCommand();
            cmd.CommandText=string.Join("\n",Schema.Migrations.Take(10))+$"""
                PRAGMA user_version=10;
                PRAGMA application_id={Schema.ApplicationId};
                INSERT INTO workspace(singleton,id,name) VALUES(1,'{Guid.NewGuid()}','V8');
                INSERT INTO pages(id,title,revision,modified) VALUES('{id}','Merkez',1,0);
                INSERT INTO blocks(id,page,position,kind,content,done) VALUES('{bid}','{id}',0,'paragraph','text',0);
                """;
            cmd.ExecuteNonQuery();
        }
        Guid child;
        using(var w=Workspace.Open(path)){
            var old=w.Load(id);
            Check(old.Blocks[0].Text=="text"&&Directory.GetFiles(dir,"v10.v10-*.atrament").Length==1,"schema 10 migration and backup");
            var tile=new Tile(Guid.NewGuid(),24,65,"Karakter",id,bid);
            var layout=new Presentation(3,1,12,6,145,Note:"Dipnot metni",Citation:"Kaynak",Canvas:new([tile],[],[new("#FF6633",2,[1,1,20,20])]));
            var a=Block.New(BlockTypes.Heading) with {Text="Güneş",Layout=layout};
            var b=Block.New().Edit("Mavi Ev").Toggle(5,7,StyleFlags.Bold).Mark(5,7,id);
            var p=w.Save(Page.New() with {Title="İlme",Parent=id,Blocks=[a,b],Data=Details.Empty with {Kind="Kişi",Categories="aile",Design=new(Header:"Üst",Footer:"Alt")}});
            child=p.Id;
            Check(w.List(query:"path:Merkez tag:aile type:Kişi text:\"Mavi Ev\" -has:file").Single().Id==child && w.List(query:"has:canvas").Count==1,"advanced search with exclusions");
            var selection=new TextRange(0,2,1,5);
            var changed=selection.Replace(p,"n ");
            Check(changed.Blocks.Single().Text=="Gün Ev"&&changed.Blocks[0].Spans.Single().Start==4&&changed.Blocks[0].References.Single().Start==4,"cross-paragraph replace preserves styles and links");
            var move=w.MoveCard(child,"Durum","","Bitti");
            Check(w.List(query:"property:Bitti").Count==1&&move.Info.Facts.Single().Value=="Bitti","board edits property");
            try{w.MoveCard(child,"Durum","","stale");throw new Exception("stale move");}catch(InvalidOperationException){}
            var sync=w.EditLive(new(child,b.Id),move.Revision,"Yeni Ev");
            Check(sync.Blocks.Last().Text=="Yeni Ev","live source update");
            try{w.EditLive(new(child,b.Id),move.Revision,"stale");throw new Exception("stale edit");}catch(InvalidOperationException){}
            w.Pin(new(Guid.NewGuid(),"Kayıt",child,a.Id,null,DateTime.Now.AddMinutes(-1),View.Pages));
            w.Pin(new(Guid.NewGuid(),"Arama",null,null,"tag:aile",null,View.Pages));
            Check(w.Pins(DateTime.Now).Count==1,"due reminder");
            Check(w.MoveCard(child,"Durum","Bitti","").Info.Facts.Length==0,"return a card to unassigned");
            var alt=w.CreateWorld("new");w.SwitchWorld(alt);Check(w.Pins().Count==0,"bookmark isolation");w.SwitchWorld("main");
            var doc=Office.Write(".docx",sync);
            using var zip=new ZipArchive(new MemoryStream(doc));
            var parsed=Office.Read(".docx",doc);
            Check(zip.GetEntry("word/header1.xml")!=null&&zip.GetEntry("word/footer1.xml")!=null&&parsed.Blocks[0].Layout is {Level:3,Note:"Dipnot metni"},"heading, header, footer and footnote DOCX");
            Check(Encoding.UTF8.GetString(Office.Write(".md",sync)).StartsWith("### Güneş"),"Markdown heading levels");
        }
        using(var w=Workspace.Open(path)){
            Check(w.Pins().Count==2&&w.Load(child).Blocks[0].Layout?.Canvas?.Cards.Single().Page==id,"canvas and pins after reopening");
            var p=w.Pins()[0];w.Unpin(p.Id);Check(w.Pins().Count==1,"remove bookmark");
        }
    }
}
