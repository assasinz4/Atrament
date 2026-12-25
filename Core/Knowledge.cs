using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

[Flags]
public enum Modules { None=0, Links=1, Sheets=2, Entities=4, Chronology=8, Tasks=16, Atlas=32 }
public enum Profile { Personal, Academic, Research, Writing, Worldbuilding, Development, Projects, Finance, Custom }
public sealed record Setup(Profile Profile,Modules Enabled)
{
    public static Modules Defaults(Profile profile)=>profile switch
    {
        Profile.Worldbuilding => Modules.Links|Modules.Entities|Modules.Chronology|Modules.Sheets|Modules.Tasks|Modules.Atlas,
        Profile.Academic or Profile.Research => Modules.Links|Modules.Entities|Modules.Sheets,
        Profile.Writing => Modules.Links|Modules.Entities|Modules.Tasks,
        Profile.Development or Profile.Projects => Modules.Links|Modules.Sheets|Modules.Tasks,
        Profile.Finance => Modules.Sheets|Modules.Tasks,
        Profile.Custom => Modules.None,
        _ => Modules.Links|Modules.Sheets
    };
}

public enum FieldType { Text, Integer, Decimal, Boolean, Reference, Pages }
public sealed record Fact(Guid Id,string Name,string Value,FieldType Type=FieldType.Text,Guid? Target=null,
    string Inverse="",long? Since=null,long? Until=null,string Source="",string Perspective="",string Canon="",Binding? Binding=null)
{
    public bool ValidAt(long? year)=>year==null || ((Since==null || Since<=year) && (Until==null || Until>=year));

    public bool Valid => Id!=Guid.Empty && !string.IsNullOrWhiteSpace(Name) && !(Since>Until) &&
        (Type==FieldType.Reference)==Target.HasValue && (Binding?.Unset==true && Target==null && Value=="" || Type switch
        {
            FieldType.Pages=>Binding?.Pages is {Length:>0} ids && ids.All(x=>x!=Guid.Empty) && ids.Distinct().Count()==ids.Length,
            FieldType.Integer=>long.TryParse(Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out _),
            FieldType.Decimal=>decimal.TryParse(Value,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _),
            FieldType.Boolean=>bool.TryParse(Value,out _),
            FieldType.Reference=>Target!=Guid.Empty,
            FieldType.Text=>!string.IsNullOrWhiteSpace(Value),
            _=>false
        });
}

public sealed record Details(string Kind,string Aliases,string Categories,string Canon,Fact[] Facts,WorldData? World=null,PageDesign? Design=null)
{
    public static readonly Details Empty=new("","","","",[]);
    public IEnumerable<Fact> At(long? year)=>Facts.Where(x=>x.ValidAt(year));
    public bool Same(Details other)=>Kind==other.Kind && Aliases==other.Aliases && Categories==other.Categories &&
        Canon==other.Canon && World==other.World && Design==other.Design && (Facts.SequenceEqual(other.Facts) || JsonSerializer.Serialize(Facts)==JsonSerializer.Serialize(other.Facts));
}
public sealed record Connection(Guid Id,Guid Other,string Title,bool Trashed,string Label,bool Incoming,long? Since,long? Until,bool Owned=false,Direction Direction=Direction.Forward);
public sealed record DetailVersion(long Revision,DateTime Recorded,Details Snapshot);

public sealed partial class Workspace
{
    public Setup Settings
    {
        get
        {
            using var cmd=Command("SELECT profile,modules FROM workspace");
            using var reader=cmd.ExecuteReader();
            if (!reader.Read()) throw new InvalidDataException();
            return new(Enum.Parse<Profile>(reader.GetString(0)),(Modules)reader.GetInt32(1));
        }
        set
        {
            using var cmd=Command("UPDATE workspace SET profile=$p,modules=$m",("$p",value.Profile.ToString()),("$m",(int)value.Enabled));
            cmd.ExecuteNonQuery();
        }
    }

    private Details? ReadDetails(Guid page,SqliteTransaction? tx=null)
    {
        using var cmd=Command("""
            SELECT kind,aliases,categories,canon,world,design FROM details WHERE page=$p;
            SELECT id,name,value,type,target,inverse,since,until,source,perspective,canon,binding
            FROM facts WHERE owner=$p ORDER BY rowid;
            """,("$p",page.ToString()));
        cmd.Transaction=tx;
        using var reader=cmd.ExecuteReader();
        if (!reader.Read()) return null;
        var info=new Details(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),[],
            reader.IsDBNull(4) ? null : JsonSerializer.Deserialize<WorldData>(reader.GetString(4)),
            reader.IsDBNull(5) ? null : JsonSerializer.Deserialize<PageDesign>(reader.GetString(5)));
        reader.NextResult();
        var facts=new List<Fact>();
        while (reader.Read())
            facts.Add(new(Guid.Parse(reader.GetString(0)),reader.GetString(1),reader.GetString(2),Enum.Parse<FieldType>(reader.GetString(3)),
                reader.IsDBNull(4) ? null : Guid.Parse(reader.GetString(4)),reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetInt64(6),reader.IsDBNull(7) ? null : reader.GetInt64(7),
                reader.GetString(8),reader.GetString(9),reader.GetString(10),
                reader.IsDBNull(11) ? null : JsonSerializer.Deserialize<Binding>(reader.GetString(11))));
        return info with { Facts=facts.ToArray() };
    }

    private void WriteDetails(Page page,SqliteTransaction tx)
    {
        var info=page.Info;
        var old=ReadDetails(page.Id,tx) ?? Details.Empty;
        if (info.Same(old)) return;
        if (info.Facts.Any(x=>!x.Valid)) throw new InvalidDataException("Invalid property or reference");
        info.World?.Validate();
        var id=page.Id.ToString();
        using var save=Command("""
            INSERT INTO details VALUES($p,$k,$a,$c,$s,$w,$anchor,$design)
            ON CONFLICT(page) DO UPDATE SET kind=$k,aliases=$a,categories=$c,canon=$s,world=$w,anchor=$anchor,design=$design;
            DELETE FROM facts WHERE owner=$p;
            INSERT INTO detail_history VALUES($p,$r,$time,$snapshot);
            """,("$p",id),("$k",info.Kind),("$a",info.Aliases),("$c",info.Categories),("$s",info.Canon),
            ("$w",info.World==null ? DBNull.Value : JsonSerializer.Serialize(info.World)),
            ("$design",info.Design==null ? DBNull.Value : JsonSerializer.Serialize(info.Design)),
            ("$anchor",(object?)info.World?.Date?.Anchor?.ToString()??DBNull.Value),
            ("$r",page.Revision+1),("$time",DateTime.UtcNow.ToString("O")),("$snapshot",JsonSerializer.Serialize(info)));
        save.Transaction=tx;
        save.ExecuteNonQuery();
        foreach (var f in info.Facts)
        {
            using var add=Command("""
                INSERT INTO facts VALUES($id,$p,$name,$v,$type,$target,$inverse,$start,$end,$src,$who,$status,$binding)
                """,("$id",f.Id.ToString()),("$p",id),("$name",f.Name),("$v",f.Value),("$type",f.Type.ToString()),
                ("$target",(object?)f.Target?.ToString() ?? DBNull.Value),("$inverse",f.Inverse),
                ("$start",(object?)f.Since ?? DBNull.Value),("$end",(object?)f.Until ?? DBNull.Value),
                ("$src",f.Source),("$who",f.Perspective),("$status",f.Canon),
                ("$binding",f.Binding==null ? DBNull.Value : JsonSerializer.Serialize(f.Binding)));
            add.Transaction=tx;
            add.ExecuteNonQuery();
        }
    }

    public List<DetailVersion> Versions(Guid page)
    {
        using var cmd=Command("SELECT revision,recorded,snapshot FROM detail_history WHERE page=$p ORDER BY revision DESC",("$p",page.ToString()));
        using var rows=cmd.ExecuteReader();
        var result=new List<DetailVersion>();
        while (rows.Read()) result.Add(new(rows.GetInt64(0),rows.GetDateTime(1),JsonSerializer.Deserialize<Details>(rows.GetString(2))!));
        return result;
    }

    public List<string> EntityTypes()
    {
        using var cmd=Command("SELECT DISTINCT kind FROM details JOIN pages ON pages.id=details.page WHERE kind<>'' AND space=$w ORDER BY kind",("$w",Space));
        using var rows=cmd.ExecuteReader();
        var result=new List<string>();
        while (rows.Read()) result.Add(rows.GetString(0));
        return result;
    }
}
