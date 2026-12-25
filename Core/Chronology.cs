using System.Numerics;

namespace Atrament.Core;

public enum Role { None, Event, Character, Book, Chapter, Scene, Plot, Mystery, Research, Word, Map, Calendar, Table, Inbox, Template, Rule }
public sealed record WorldData(Role Role=Role.None,DateSpec? Date=null,int Order=0,int Goal=0,int? Reveal=null,
    bool Complete=false,string Months="",string Era="",long Epoch=0,string Exception="",bool Publish=false)
{
    public void Validate()
    {
        if (!Enum.IsDefined(Role) || Goal<0 || Reveal<0 || Date?.Duration<0 || Date?.Ordinal<1 || Date?.RepeatYears<0 || Date?.RepeatCount is <1 or >1000)
            throw new InvalidDataException("Invalid date, goal or milestone");
        if (Role==Role.Calendar) CalendarSpec.From(this);
    }
}

public sealed record DateSpec(long? Year,Guid? Anchor=null,long Offset=0,bool Approximate=false,
    long Duration=0,Guid? Calendar=null,int Ordinal=1,long DayOffset=0,int RepeatYears=0,int RepeatCount=1);

public sealed record CalendarSpec(string Era,long Epoch,int[] Months)
{
    public static CalendarSpec Default {get;}=new("",0,[365]);
    public int Length=>Months.Sum();

    public static CalendarSpec From(WorldData data)
    {
        var lengths=data.Months.Split(',',StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();
        if (lengths.Length>1000 || lengths.Any(n=>n is <1 or >100000)) throw new InvalidDataException("Invalid month lengths");
        return new(data.Era,data.Epoch,lengths);
    }

    public (BigInteger Year,int Day) Normalize(BigInteger year,BigInteger day)
    {
        var carry=BigInteger.DivRem(day-1,Length,out var rest);
        if (rest<0) { rest+=Length; carry--; }
        return (year+carry,(int)rest+1);
    }

    public string Format(BigInteger year,int day)
    {
        var m=0;
        while (day>Months[m]) day-=Months[m++];
        return $"{year-Epoch} · {m+1}/{day} {Era}".TrimEnd();
    }
}

public sealed record Moment(BigInteger Year,int Day,BigInteger LastYear,int LastDay,bool Approximate,Guid? Calendar,CalendarSpec Spec)
{
    public string Caption=>(Approximate ? "≈ " : "")+(Calendar==null && Day==1 ? Year.ToString() : Spec.Format(Year,Day))+
        (Year==LastYear && Day==LastDay ? "" : " – "+Spec.Format(LastYear,LastDay));
    public bool Includes(long year)=>Year<=year && LastYear>=year;
}

public sealed record Entry(Guid Id,string Title,Details Info,Guid? Parent)
{
    public WorldData Meta=>Info.World??new();
}

public sealed partial class WorldIndex
{
    public IReadOnlyDictionary<Guid,Entry> Entries {get;}
    private readonly Dictionary<Guid,Moment?> resolved=[];
    public Dictionary<Guid,string> Problems {get;}=[];
    public WorldIndex(IEnumerable<Entry> items)=>Entries=items.ToDictionary(x=>x.Id);

    public Moment? Resolve(Guid id)
    {
        if (resolved.TryGetValue(id,out var ready)) return ready;
        var path=new Stack<Entry>();
        var visited=new HashSet<Guid>();
        var current=id;
        Moment? result=null;
        string? error=null;
        while (true)
        {
            if (!visited.Add(current)) { error="cycle"; break; }
            if (resolved.TryGetValue(current,out result)) { error=Problems.GetValueOrDefault(current); break; }
            if (!Entries.TryGetValue(current,out var e)) { error="missing"; break; }
            path.Push(e);
            if (e.Meta.Date?.Anchor is not Guid anchor) break;
            current=anchor;
        }
        while (path.TryPop(out var item))
        {
            var date=item.Meta.Date;
            if (error==null && date!=null)
            {
                if (date.Anchor!=null && result==null) error="missing";
                else if (date.Anchor!=null || date.Year!=null)
                {
                    var calendar=result?.Calendar??date.Calendar;
                    var spec=CalendarSpec.Default;
                    if (calendar is Guid key)
                    {
                        if (!Entries.TryGetValue(key,out var definition) || definition.Meta.Role!=Role.Calendar) error="missing";
                        else spec=CalendarSpec.From(definition.Meta);
                    }
                    if (date.Anchor==null && date.Ordinal>spec.Length) error="invalidDay";
                    if (error==null)
                    {
                        var start=result?.Year ?? (new BigInteger(date.Year!.Value)+spec.Epoch);
                        var (year,day)=spec.Normalize(start+date.Offset,new BigInteger(result?.Day??date.Ordinal)+date.DayOffset);
                        var end=spec.Normalize(year,new BigInteger(day)+date.Duration);
                        result=new(year,day,end.Year,end.Day,date.Approximate || result?.Approximate==true,calendar,spec);
                    }
                }
            }
            if (error!=null) { Problems[item.Id]=error; result=null; }
            resolved[item.Id]=result;
        }
        return result;
    }

    public string? Age(Guid id,long year)
    {
        if (Resolve(id) is not { } birth || year<birth.Year) return null;
        return (birth.Approximate ? "≈ " : "")+(year-birth.Year);
    }

    public bool Active(Fact fact,long? at)
    {
        if (at==null) return true;
        if (fact.Binding?.From is Guid first && (Resolve(first) is not { } a || a.Year>at)) return false;
        if (fact.Binding?.To is Guid last && (Resolve(last) is not { } b || b.LastYear<at)) return false;
        return fact.ValidAt(at);
    }

    public string? Value(Fact fact,long? year)
    {
        if (fact.Binding?.ComputedFrom is not Guid id) return fact.Value;
        return fact.Binding.Age ? (year is long y ? Age(id,y) : null) : Resolve(id)?.Caption;
    }
}
