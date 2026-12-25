using Atrament.Core;
using Microsoft.Data.Sqlite;

internal static class KnowledgeChecks
{
    public static void Run(string folder)
    {
        var path=Path.Combine(folder,"universe.atrament");
        var copy=Path.Combine(folder,"universe-backup.atrament");
        using var work=Workspace.Create(path,"İki Güneş");
        work.Settings=new(Profile.Worldbuilding,Setup.Defaults(Profile.Worldbuilding));
        var realm=work.Save(Page.New() with { Title="Arda" });
        var person=work.Save(Page.New() with { Title="Lira" });
        var tale=work.Save(Page.New() with { Title="Kronik" });
        var originalBlock=person.Blocks.Single().Id;
        var office=new Fact(Guid.NewGuid(),"Görev","Yönetici",Since:-9000000000,Until:25,Source:"Tablet",Perspective:"Saray");
        var competing=office with { Id=Guid.NewGuid(),Value="Gezgin",Perspective="Yolcu" };
        var relation=new Fact(Guid.NewGuid(),"Yönetir","",FieldType.Reference,realm.Id,"Yöneten",-20,2);
        var character=new Details("Zamansız","Lia","Tanrı, Gezgin","Taslak",[office,competing,relation]);
        person=work.Save(person with { Data=character });
        Check(work.List(View.Entities,"Lia").Single().Id==person.Id && work.EntityTypes().Contains("Zamansız"),"custom type and aliases");
        Check(work.Load(person.Id).Info.At(-7000000000).Count()==2 && !person.Info.At(26).Any(),"conflicting sources, deep history and unknown years");
        Check(work.Connections(realm.Id,2).Single().Label=="Yöneten" && work.Connections(realm.Id,3).Count==0,"inverse and time-filtered links");
        var mentioned=relation with { Id=Guid.NewGuid(),Target=person.Id,Name="Atıf",Inverse="" };
        tale=work.Save(tale with { Data=Details.Empty with { Facts=[mentioned] } });
        realm=work.Save(realm with { Data=Details.Empty with { Facts=[mentioned with { Id=Guid.NewGuid(),Target=tale.Id }] } });
        Check(work.Impact(realm.Id,0).Keys.ToHashSet().SetEquals([person.Id,tale.Id]),"cyclic and transitive incoming links");
        person=work.Save(person with { Title="Lira II", Data=character with { Kind="",Canon="Kanon" } });
        Check(work.Connections(realm.Id).Any(x=>x.Title=="Lira II") && work.Load(person.Id).Blocks.Single().Id==originalBlock &&
            work.Versions(person.Id).Last().Snapshot.Canon=="Taslak","rename, preserve ordinary page and canon history");
        try
        {
            work.Save(person with { Title="bad",Data=character with { Facts=[relation with { Target=Guid.NewGuid() }] } });
            throw new Exception("Invalid reference accepted");
        }
        catch(SqliteException) { }
        Check(work.Load(person.Id).Title==person.Title && work.Versions(person.Id).Count==2,"atomic rejection of invalid references");
        person=work.Save(person with { Trashed=true });
        Check(work.Connections(tale.Id).Any(x=>x.Trashed),"trashed target signaled");
        work.Save(person with { Trashed=false });
        work.Backup(copy);
        using var restored=Workspace.Open(copy);
        Check(restored.Settings==work.Settings && restored.Load(person.Id).Info.Same(person.Info) &&
            restored.Connections(realm.Id,0).Count==2,"portable profile, facts and reference graph");
        SheetChecks(work);
        var export=Path.Combine(folder,"complete.json");
        work.Attach(work.Load(realm.Id),"Not.txt",[1,2,3]);
        work.ExportJson(export);
        using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(export));
        var doc=json.RootElement;
        Check(doc.GetProperty("facts").GetArrayLength()==5 && doc.GetProperty("pages").GetArrayLength()==5 &&
            doc.GetProperty("assets")[0].GetProperty("data").GetBytesFromBase64().SequenceEqual(new byte[]{1,2,3}) &&
            doc.GetProperty("detail_history")[0].GetProperty("snapshot").GetProperty("Kind").GetString()=="Zamansız","open JSON with structured history, references, pages and bytes");
    }

    private static void SheetChecks(Workspace w)
    {
        var a=Block.New(BlockTypes.Sheet);
        var b=Block.New(BlockTypes.Sheet);
        var first=new Sheet();
        var second=new Sheet();
        first[0,0]="10"; first[1,0]="20"; first[2,0]="=SUM($A$1:A2)";
        first[3,0]="=AVERAGE(A1:A2)*2+ABS(-3)";
        first[4,0]="=COUNT(A1:A4)+MIN(A1:A2)+MAX(A1:A2)";
        first[5,0]="=(2+3)*-2";
        first[0,1]="=1/0"; first[1,1]="=Z9"; first[2,1]="=RUN(1)"; first[3,1]="=SUM(A1:";
        second[0,0]=$"=[{a.Id}]!A3*2";
        first[0,2]=$"=[{b.Id}]!C1";
        second[0,2]=$"=[{a.Id}]!C1";
        var owner=w.Save(Page.New() with { Blocks=[a with { Text=first.ToString() }] });
        w.Save(Page.New() with { Blocks=[b with { Text=second.ToString() }] });
        var engine=new Calculation(w.LoadSheet);
        Check(engine.Display(b.Id,0,0)=="60" && engine.Display(a.Id,3,0)=="33" && engine.Display(a.Id,4,0)=="34" &&
            engine.Display(a.Id,5,0)=="-10","formulas, precedence, ranges and cross-page calculation");
        var errors=new[]{engine.Display(a.Id,0,2),engine.Display(a.Id,0,1),engine.Display(a.Id,1,1),
            engine.Display(a.Id,2,1),engine.Display(a.Id,3,1)};
        Check(errors.SequenceEqual(["#CYCLE!","#DIV/0!","#REF!","#NAME?","#FORMULA!"]),
            "cross-sheet cycle, unsupported functions and invalid references "+string.Join(", ",errors));
        first[1,0]="30";
        w.Save(owner with { Title="Yeni ad",Blocks=[a with { Text=first.ToString() }] });
        Check(new Calculation(w.LoadSheet).Display(b.Id,0,0)=="80","recalculation after source edit and rename");
    }
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }
}
