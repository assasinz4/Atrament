using Atrament.Core;
using Microsoft.Data.Sqlite;
using System.Diagnostics;

if (args is ["crash", var file])
{
    using var db = OpenRaw(file);
    Execute(db, "BEGIN IMMEDIATE; UPDATE pages SET title='lost'; UPDATE blocks SET content=hex(randomblob(100000)); PRAGMA cache_size=1;");
    Environment.Exit(42);
}
var dir = Directory.CreateTempSubdirectory("atrament-");
try
{
    var path = Path.Combine(dir.FullName, "çalışma.atrament");
    ReleaseChecks.Run(Path.Combine(dir.FullName,"0.7.atrament"));
    VersionEight.Run(dir.FullName);
    VersionNine.Run(dir.FullName);
    MarkdownChecks.Run(dir.FullName);
    LinkChecks.Run(dir.FullName);
    EncryptionChecks.Run(dir.FullName);
    HubChecks.Run(dir.FullName);
    var old11=Path.Combine(dir.FullName,"v11.atrament");
    var originalId=Guid.NewGuid();
    using(var prior11=OpenRaw(old11))
        Execute(prior11,string.Join("\n",Schema.Migrations.Take(11))+$"""
            PRAGMA user_version=11;
            PRAGMA application_id={Schema.ApplicationId};
            INSERT INTO workspace(singleton,id,name) VALUES(1,'{Guid.NewGuid()}','0.9');
            INSERT INTO pages(id,title,revision,modified) VALUES('{originalId}','Before',1,0);
            INSERT INTO blocks(id,page,position,kind,content,done) VALUES('{Guid.NewGuid()}','{originalId}',0,'markdown','## Başlık',0);
            """);
    using(var upgraded11=Workspace.Open(old11))
        Check(Directory.GetFiles(dir.FullName,"v11.v11-*.atrament").Length==1&&
            MarkdownDocument.Expand(upgraded11.Load(originalId)).Blocks[0].Text=="Başlık","schema 11 backup and editable Markdown projection");
    var backup = Path.Combine(dir.FullName, "backup.atrament");
    var task = new Block(Guid.NewGuid(), BlockTypes.Task, "Yarın İzmir 🖋", true);
    var draft = Page.New() with { Title = "Deneme", Blocks = [Block.New(), task] };
    Guid workspaceId;
    using (var w = Workspace.Create(path,"Kişisel"))
    {
        workspaceId = w.Id;
        draft = w.Save(draft);
        w.Rename("Arşiv");
        Throws<SqliteException>(() => Workspace.Open(path).Dispose());
        Throws<IOException>(() => Workspace.Create(path, "other").Dispose());
        Check(w.List(query:"Yarın").Single().Id == draft.Id, "search, writer lock and overwrite refusal");
    }
    using (var w = Workspace.Open(path))
    {
        var page = w.Load(draft.Id);
        Check(w.Id == workspaceId && w.Name == "Arşiv" && page.Blocks.SequenceEqual(draft.Blocks), "restart and Unicode IDs/content");
        var edited = w.Save(page with { Title = "New", Blocks = [task,page.Blocks[0]], Starred = true });
        Throws<InvalidOperationException>(() => w.Save(page));
        Check(w.List(View.Favorites).Single().Title == "New" && w.Load(page.Id).Blocks[0] == task, "rename, reorder, stale write");
        var other = w.Save(Page.New());
        Throws<SqliteException>(() => w.Save(edited with { Title = "bad", Blocks = [task, other.Blocks[0]] }));
        Check(w.Load(page.Id).Title == "New" && w.Load(page.Id).Blocks.Count == 2, "rollback after block ID collision");
        var trashed = w.Save(edited with { Trashed = true });
        Check(w.List(View.Trash).Single().Id == page.Id && w.List().Count == 1, "trash");
        w.Save(trashed with { Trashed = false });
        w.Backup(backup);
        Throws<IOException>(() => w.Backup(backup));
    }
    using (var w = Workspace.Open(backup))
        Check(w.List().Count == 2 && w.Load(draft.Id).Blocks[0] == task, "restore and backup");
    using (var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
        { UseShellExecute = false, CreateNoWindow = true, ArgumentList = { "crash", path } })!)
    {
        child.WaitForExit();
        using var w = Workspace.Open(path);
        Check(child.ExitCode == 42 && w.Load(draft.Id).Title == "New" && w.Load(draft.Id).Blocks[0] == task, "interrupted transaction");
    }
    var old = Path.Combine(dir.FullName, "v1.atrament");
    var v9=Path.Combine(dir.FullName,"v9.atrament");
    using(var db=OpenRaw(v9))
    {
        Execute(db,string.Join("\n",Schema.Migrations.Take(9))+$"""
            PRAGMA application_id={Schema.ApplicationId};
            PRAGMA user_version=9;
            INSERT INTO workspace(singleton,id,name) VALUES(1,'{workspaceId}','0.7');
            INSERT INTO pages(id,title,revision,modified,locked) VALUES('{draft.Id}','Saved',1,0,1);
            INSERT INTO blocks(id,page,position,kind,content,done) VALUES('{task.Id}','{draft.Id}',0,'paragraph','Note',0);
            INSERT INTO text_links VALUES('{task.Id}',0,4,'{draft.Id}','{task.Id}','');
            """);
    }
    using(var upgraded=Workspace.Open(v9))
        Check(upgraded.Load(draft.Id) is {Locked:true,Folder:false} migrated &&
            migrated.Blocks[0].References.Single().Destination==task.Id &&
            Directory.GetFiles(dir.FullName,"v9.v9-*.atrament").Length==1,"0.7 backup and schema 9 locks and targets retained");
    var prior=Path.Combine(dir.FullName,"v8.atrament");
    using(var db=OpenRaw(prior))
    {
        Execute(db,string.Join("\n",Schema.Migrations.Take(8))+$"""
            PRAGMA application_id={Schema.ApplicationId};
            PRAGMA user_version=8;
            INSERT INTO workspace(singleton,id,name) VALUES(1,'{workspaceId}','0.6');
            INSERT INTO pages(id,title,revision,modified) VALUES('{draft.Id}','Title',1,0);
            INSERT INTO blocks(id,page,position,kind,content,done) VALUES('{task.Id}','{draft.Id}',0,'paragraph','Text',0);
            INSERT INTO text_links VALUES('{task.Id}',0,4,'{draft.Id}');
            """);
    }
    using(var upgraded=Workspace.Open(prior))
        Check(upgraded.Load(draft.Id).Blocks.Single().References.Single()==new TextLink(0,4,draft.Id) &&
            Directory.GetFiles(dir.FullName,"v8.v8-*.atrament").Length==1,"0.6 backup and schema 8 link migration");
    using (var db = OpenRaw(old))
    {
        Execute(db, Schema.Migrations[0] + $"""
            PRAGMA application_id={Schema.ApplicationId};
            PRAGMA user_version=1;
            INSERT INTO workspace VALUES(1,'{workspaceId}','Legacy');
            INSERT INTO pages VALUES('{draft.Id}','Title',NULL,1,0);
            INSERT INTO blocks VALUES('{task.Id}','{draft.Id}',0,'paragraph','Body',0);
            """);
    }
    using (var w = Workspace.Open(old))
        Check(w.Load(draft.Id).Blocks.Single().Text == "Body" && w.List().Count == 1, "v1 migration");
    using (var db=OpenRaw(Directory.GetFiles(dir.FullName,"v1.v1-*.atrament").Single()))
    {
        using var verify=db.CreateCommand();
        verify.CommandText="PRAGMA user_version";
        Check((long)verify.ExecuteScalar()! == 1,"pre-migration copy retains old version");
    }
    using (var db = OpenRaw(old)) Execute(db,"PRAGMA user_version=100;");
    Throws<InvalidDataException>(() => Workspace.Open(old).Dispose());
    using (var db = OpenRaw(old)) Execute(db,"PRAGMA user_version=2; PRAGMA application_id=0;");
    Throws<InvalidDataException>(() => Workspace.Open(old).Dispose());
    Check(true, "future and unrelated files refused");
    KnowledgeChecks.Run(dir.FullName);
    WorldChecks.Run(dir.FullName);
    ScopeChecks.Run(dir.FullName);
    EditingChecks.Run(dir.FullName);
    using (var w=Workspace.Create(Path.Combine(dir.FullName,"tree.atrament"),"Tree"))
    {
        var parent=w.Save(Page.New());
        var childPage=w.Save(Page.New() with { Parent=parent.Id });
        var leaf=w.Save(Page.New() with { Parent=childPage.Id });
        Throws<SqliteException>(()=>w.Save(parent with { Parent=leaf.Id }));
        Check(Hierarchy.Tree(w.List(),new HashSet<Guid>()).Select(x=>x.Depth).SequenceEqual([0,1,2]) &&
            Hierarchy.Tree(w.List(),new HashSet<Guid>{parent.Id}).Count()==1,"hierarchy, collapse and cycle rollback");
        var move=w.Save(leaf with { Parent=parent.Id });
        Check(w.Load(leaf.Id).Parent==parent.Id && w.Load(leaf.Id).Blocks[0].Id==leaf.Blocks[0].Id,"move preserves identity");
        var rich=Block.New().Edit("Atrament yazı").Toggle(0,8,StyleFlags.Bold).Toggle(4,13,StyleFlags.Italic);
        var edit=w.Save(move with { Blocks=[rich] });
        var round=w.Load(edit.Id).Blocks.Single();
        Check(round.Spans.SequenceEqual([new SpanStyle(0,4,StyleFlags.Bold),new SpanStyle(4,4,StyleFlags.Bold|StyleFlags.Italic),
            new SpanStyle(8,5,StyleFlags.Italic)]) && w.List(query:"yazı").Single().Id==leaf.Id,"overlapping rich styles and plain search");
        var shifted=round.Edit("At✨rament yazı").Toggle(0,9,StyleFlags.Bold);
        Check(shifted.Spans.SequenceEqual([new SpanStyle(5,9,StyleFlags.Italic)]) &&
            shifted.Edit("").Spans.Count==0,"style inheritance and deletion");
        var h=new History();
        h.Record(edit);
        var modified=w.Save(edit with { Title="New",Blocks=[shifted] });
        var undone=w.Save(h.Step(modified,false));
        Check(undone.Title==edit.Title && undone.Blocks[0]==rich &&
            w.Save(h.Step(undone,true)).Blocks[0]==shifted,"undo and redo across committed revisions");
        byte[] data=[0,25,255,1,9];
        var doc=w.Attach(w.Load(leaf.Id),"Ek.bin",data);
        var copy=w.Attach(doc,"Kopya.bin",data);
        Check(copy.Blocks[^1].Asset==doc.Blocks[^1].Asset &&
            copy.Blocks[^1].Id!=doc.Blocks[^1].Id,"attachment identity and deduplication");
        var md=Block.New(BlockTypes.Markdown) with { Text="# Not\n> test" };
        w.Save(copy with { Blocks=[..copy.Blocks,md] });
        var packed=Path.Combine(dir.FullName,"packed.atrament");
        w.Backup(packed);
        using var restored=Workspace.Open(packed);
        var recovered=restored.Load(leaf.Id);
        Check(restored.ReadAsset(recovered.Blocks[^2]).SequenceEqual(data) &&
            recovered.Blocks[^1]==md,"binary and Markdown backup round trip");
    }
}
finally { dir.Delete(true); }

static SqliteConnection OpenRaw(string path)
{
    var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=path, Pooling=false }.ToString());
    db.Open();
    return db;
}
static void Execute(SqliteConnection db, string sql)
{
    using var cmd = db.CreateCommand();
    cmd.CommandText = sql;
    cmd.ExecuteNonQuery();
}
static void Check(bool passed, string test)
{
    if (!passed) throw new Exception(test);
    Console.WriteLine("PASS " + test);
}
static void Throws<T>(Action action) where T:Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception("Expected " + typeof(T).Name);
}
