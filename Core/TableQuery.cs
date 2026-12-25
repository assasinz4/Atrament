using System.Text.Json;

namespace Atrament.Core;

public sealed record TableQuery(View View,string Search,string? Field=null,int Comparison=0,string Term="",
    bool Atlas=false,long? Year=null,string? Perspective=null,Guid? Branch=null)
{
    public Block AsBlock()=>Block.New(BlockTypes.Query) with {Text=JsonSerializer.Serialize(this)};
    public static TableQuery Parse(string raw)
    {
        var q=JsonSerializer.Deserialize<TableQuery>(raw);
        if(q==null || !Enum.IsDefined(q.View) || q.Search==null || q.Term==null || q.Comparison is <0 or >6)throw new InvalidDataException();
        return q;
    }
    public bool Accept(string value)
    {
        if(Term=="")return true;
        int order=decimal.TryParse(value,out var a) && decimal.TryParse(Term,out var b) ? a.CompareTo(b)
            :string.Compare(value,Term,StringComparison.CurrentCultureIgnoreCase);
        return Comparison switch {0=>order==0,1=>order!=0,2=>order>0,3=>order>=0,4=>order<0,5=>order<=0,
            _=>value.Contains(Term,StringComparison.CurrentCultureIgnoreCase)};
    }
    public static bool Match(Entry e,string search)=>
        string.Join(" ",e.Title,e.Info.Aliases,e.Info.Kind,e.Info.Categories,e.Info.Canon,
            string.Join(' ',e.Info.Facts.Select(f=>f.Name+" "+f.Value))).Contains(search,StringComparison.CurrentCultureIgnoreCase);

    public IEnumerable<(Guid Id,string Title,string Value)> Rows(Workspace work,string unknown)
    {
        if(!Atlas)
        {
            foreach(var item in work.List(View,Search).OrderBy(p=>p.Title))
                yield return (item.Id,item.Title,work.Preview(item.Id));
            yield break;
        }
        if(Branch.HasValue && !work.Scenarios().Any(x=>x.Id==Branch))yield break;
        var index=work.Index(Branch).Project(Year,Perspective);
        foreach(var e in index.Entries.Values.Where(e=>Match(e,Search)).OrderBy(e=>e.Title))
        {
            var values=e.Info.Facts.Where(f=>Field==null || f.Name==Field).Select(f=>index.DisplayValue(e,f,Year,unknown)).Where(Accept).ToList();
            if(values.Count>0)yield return (e.Id,e.Title,string.Join(" · ",values));
        }
    }
}
