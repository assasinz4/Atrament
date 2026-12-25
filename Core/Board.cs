namespace Atrament.Core;

public sealed partial class Workspace
{
    // Only an explicit, unambiguous, untimed text property can be changed by a card move.
    public static bool LaneField(Fact f)=>f.Type==FieldType.Text && f.Binding==null && f.Since==null &&
        f.Until==null && f.Perspective.Length==0 && f.Canon.Length==0 && f.Source.Length==0;
    public Page MoveCard(Guid id,string key,string from,string to)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var p=Load(id);
        var facts=p.Info.Facts.Where(f=>f.Name==key).ToArray();
        if(p.ReadOnly || facts.Length>1 || (facts.Length==1&&!LaneField(facts[0])) ||
            (facts.FirstOrDefault()?.Value??"")!=from)throw new InvalidOperationException("Card changed, read-only or ambiguous");
        Fact[] next=to==""?p.Info.Facts.Where(f=>f.Name!=key).ToArray():facts.Length==0?[..p.Info.Facts,new Fact(Guid.NewGuid(),key,to)]:
            p.Info.Facts.Select(f=>f.Name==key?f with {Value=to}:f).ToArray();
        return Save(p with {Data=p.Info with {Facts=next}});
    }
}
