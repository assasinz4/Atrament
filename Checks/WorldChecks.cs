using Atrament.Core;
using System.Numerics;

internal static class WorldChecks
{
    public static void Run(string folder)
    {
        using var w=Workspace.Create(Path.Combine(folder,"lore.atrament"),"Chronicles");
        Page Add(string title,WorldData world,params Fact[] facts)=>w.Save(Page.New() with
        {
            Title=title,Data=Details.Empty with {World=world,Facts=facts},
            Blocks=[Block.New().Edit("text "+title)]
        });
        var cal=Add("Sun",new(Role.Calendar,Months:"20,25,15",Era:"E",Epoch:-100));
        var birth=Add("Mira",new(Role.Character,new(-10,Calendar:cal.Id,Ordinal:60,Approximate:true)));
        var battle=Add("Siege",new(Role.Event,new(null,birth.Id,Offset:20,DayOffset:1,Duration:60)));
        var link=new Fact(Guid.NewGuid(),"Mayor","",FieldType.Reference,birth.Id,Binding:new(From:battle.Id));
        var age=new Fact(Guid.NewGuid(),"Age","ƒ",Binding:new(ComputedFrom:birth.Id,Age:true));
        var city=Add("River",new(),link,age);
        var index=w.Index();
        Check(index.Resolve(battle.Id) is { Approximate:true,Day:1 } date && date.Year==-89 && date.LastYear==-88 &&
            date.Caption.Contains("E"),"fictional calendar, carry, era, duration, approximate inheritance");
        Check(!index.Active(link,-90) && index.Active(link,-89) && index.Value(age,-89)=="≈ 21","event-driven validity and age");
        Check(index.Affected(cal.Id).Count==3,"retcon reverse traversal");
        var story=Add("Story",new(Role.Scene),new Fact(Guid.NewGuid(),"source","",FieldType.Reference,city.Id));
        var revised=birth.Info with { World=new(Role.Character,new(5,Calendar:cal.Id)) };
        var scenario=w.CreateScenario("Else");
        w.Propose(scenario.Id,birth.Id,revised);
        Check(w.Index(scenario.Id).Resolve(battle.Id)?.Year==-75 && w.Index().Resolve(battle.Id)?.Year==-89,
            "scenario recalculates dates independently");
        w.MergeScenario(scenario.Id,new HashSet<Guid>{birth.Id});
        index=w.Index();
        Check(index.Resolve(battle.Id)?.Year==-75 && !index.Active(link,-89) && index.Value(age,-89)=="6","selective merge propagates dates, relationships and age");
        w.Propose(scenario.Id,city.Id,city.Info with {Canon="Alternate"});
        w.Propose(scenario.Id,story.Id,story.Info with {Canon="Alternate"});
        story=w.Save(story with {Data=story.Info with {Canon="Edited"}});
        bool conflict=false;
        try {w.MergeScenario(scenario.Id,new HashSet<Guid>{story.Id,city.Id});}
        catch(InvalidOperationException) {conflict=true;}
        Check(conflict && w.Load(city.Id).Info.Canon=="" && w.Changes(scenario.Id).Count==2,"conflict leaves all selections untouched");
        var a=Guid.NewGuid();var b=Guid.NewGuid();
        var loop=new WorldIndex([new Entry(a,"a",Details.Empty with {World=new(Role.Event,new(null,b))},null),
            new Entry(b,"b",Details.Empty with {World=new(Role.Event,new(null,a))},null)]);
        Check(loop.Resolve(a)==null && loop.Problems[b]=="cycle","cycle detection without recursion");
        var centuries=Add("Far",new(Role.Event,new(long.MaxValue,Offset:9)));
        Check(w.Index().Resolve(centuries.Id)?.Year==(BigInteger)long.MaxValue+9,"beyond 64-bit date range");
        var one=new Fact(Guid.NewGuid(),"Location","A",Since:1,Until:5);
        var second=one with {Id=Guid.NewGuid(),Value="B",Since=5};
        var ambiguous=Add("Mirror",new(Exception:"overlap"),one,second);
        var account=Add("Lore",new(),one with {Id=Guid.NewGuid()},second with {Id=Guid.NewGuid(),Perspective="Narrator"});
        var warnings=w.Index().Check().ToList();
        Check(warnings.Any(x=>x.Page==ambiguous.Id && x.Excepted) && warnings.All(x=>x.Page!=account.Id),
            "intentional exception and distinct perspectives");
        var copy=w.Instantiate(city.Id,"Second River");
        Check(!copy.Info.Facts.Select(x=>x.Id).Intersect(city.Info.Facts.Select(x=>x.Id)).Any() &&
            copy.Info.Facts.All(x=>x.Target==null) && copy.Blocks[0].Id!=city.Blocks[0].Id,"templates do not create relationship edges");
        var draft=w.Save(Page.New() with {Title="Mira", Blocks=[Block.New().Edit("Mira visits River.")]});
        Check(w.Connections(draft.Id).Count==0,"matching titles and prose create no edges");
        Check(WorldIndex.Generate("ab|cd\nef|gh",11)==WorldIndex.Generate("ab|cd\nef|gh",11),"procedural seed replay");
        var secret=Add("HiddenTitle",new(Publish:true,Reveal:20));
        var visible=Add("<script>",new(Publish:true),new Fact(Guid.NewGuid(),"HiddenEdge","",FieldType.Reference,secret.Id,Binding:new(Reveal:1)));
        var html=w.Wiki(new HashSet<Guid>{visible.Id,secret.Id,story.Id},10);
        Check(html.Contains("&lt;script&gt;") && !html.Contains("<script>") && !html.Contains("Hidden") &&
            !html.Contains("Story") && !html.Contains(secret.Id.ToString("N")),"wiki output excludes hidden pages, links, identifiers and markup");
        var twin=Add("River",new());
        var grid=new Sheet();
        grid[0,0]="7";
        var original=Block.New(BlockTypes.Sheet) with {Text=grid.ToString()};
        twin=w.Save(twin with {Blocks=[original]});
        var source=Add("Source",new(),link with {Id=Guid.NewGuid(),Target=twin.Id});
        Check(w.Index().Duplicates().Any(g=>g.Key=="River"),"duplicate candidates");
        w.MergeEntries(city.Id,twin.Id);
        Check(w.ResolveId(twin.Id)==city.Id && w.Load(twin.Id).Trashed && w.Load(source.Id).Info.Facts.Single().Target==city.Id &&
            w.Load(city.Id).Blocks.Count==2,"transactional merge, redirects and retained original");
        var updated=w.Load(city.Id);
        grid[0,0]="15";
        w.Save(updated with { Blocks=[updated.Blocks[0],updated.Blocks[1] with {Text=grid.ToString()}] });
        var consumer=Block.New(BlockTypes.Sheet) with {Text=$"=[{original.Id}]!A1*2"};
        w.Save(Page.New() with { Blocks=[consumer] });
        Check(new Calculation(w.LoadSheet).Display(consumer.Id,0,0)=="30","existing formula ID follows the edited sheet after merge");
        var path=Path.Combine(folder,"atlas-copy.atrament");
        w.Backup(path);
        using var restored=Workspace.Open(path);
        Check(restored.ResolveId(twin.Id)==city.Id && restored.Changes(scenario.Id).Count==2 && restored.Index().Resolve(battle.Id)?.Year==-75,
            "reopen restored workspace with branches and derived time");
    }

    private static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidDataException(name);
        Console.WriteLine("PASS "+name);
    }
}
