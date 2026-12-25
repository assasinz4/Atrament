using System.Text;
using Microsoft.Data.Sqlite;

namespace Atrament.Core;

public sealed record RevisionPair(string World,Page Before,Page After);
public sealed record BatchPlan(Guid Workspace,IReadOnlyList<RevisionPair> Changes);
public sealed partial class Workspace
{
    public IEnumerable<(string World,Page Page)> ActiveDocuments(bool everywhere=false)
    {
        using var cmd=Command("SELECT space,id FROM pages WHERE NOT trashed AND ($all OR space=$w) ORDER BY space,title",("$all",everywhere),("$w",Space));
        using var rows=cmd.ExecuteReader();
        var ids=new List<(string Space,Guid Id)>();
        while(rows.Read()) ids.Add((rows.GetString(0),Guid.Parse(rows.GetString(1))));
        rows.Close();
        foreach (var (space,id) in ids) yield return (space,ReadPage(id,space));
    }

    public BatchPlan PreviewBatch(ISet<Guid> ids,Func<Page,Page> change,bool everywhere=false)
    {
        var edits=new List<RevisionPair>();
        foreach (var (world,before) in ActiveDocuments(everywhere))
        {
            if (before.ReadOnly || !ids.Contains(before.Id)) continue;
            var after=change(before);
            if (before.Id!=after.Id || before.Revision!=after.Revision || after.Trashed) throw new InvalidOperationException();
            if (after.Title!=before.Title || !after.Info.Same(before.Info) || !after.Blocks.SequenceEqual(before.Blocks))
                edits.Add(new(world,before,after));
        }
        return new(Id,edits);
    }

    public BatchPlan CommitBatch(BatchPlan plan)
    {
        if(plan.Workspace!=Id || plan.Changes.Count==0) throw new InvalidOperationException("Invalid batch");
        var back=new List<RevisionPair>();
        using var tx=db.BeginTransaction();
        foreach(var pair in plan.Changes)
        {
            if (pair.After.Id!=pair.Before.Id || pair.Before.Revision!=pair.After.Revision ||
                pair.Before.Revision<1 || pair.After.Blocks.Count==0) throw new InvalidOperationException();
            foreach(var block in pair.After.Blocks) BlockTypes.Validate(block);
            var saved=WritePage(pair.After,null,tx,pair.World);
            back.Add(new(pair.World,saved,pair.Before with { Revision=saved.Revision }));
        }
        tx.Commit();
        return new(Id,back);
    }
}

public static class Batch
{
    public sealed record Hit(Guid Page,Guid Block,int Start,string Context);
    private static IEnumerable<(int Start,int End,string Label)> Ranges(Block block)
    {
        if(block.Kind is BlockTypes.File or BlockTypes.Reference or BlockTypes.Query)yield break;
        if(block.Kind!=BlockTypes.Sheet){yield return (0,block.Text.Length,"");yield break;}
        int offset=0,row=0;
        foreach(var line in block.Text.Split('\n'))
        {
            int col=0;
            foreach(var cell in line.Split('\t'))
            {
                if(!cell.StartsWith('='))yield return (offset,offset+cell.Length,Sheet.Address(row,col)+" · ");
                offset+=cell.Length+1;col++;
            }
            row++;
        }
    }

    private static IEnumerable<(int Pos,int Start,int End,string Label)> Occurrences(Block block,string find)
    {
        foreach(var (start,end,label) in Ranges(block))
        {
            for(int next=start;next<=end-find.Length;)
            {
                var pos=block.Text.IndexOf(find,next,end-next,StringComparison.Ordinal);
                if(pos<0)break;
                yield return (pos,start,end,label);
                next=pos+find.Length;
            }
        }
    }

    public static IEnumerable<Hit> Matches(Page page,string find)
    {
        ArgumentException.ThrowIfNullOrEmpty(find);
        foreach(var b in page.Blocks.Prepend(new Block(Guid.Empty,"title",page.Title)))
        foreach(var (i,start,end,label) in Occurrences(b,find))
            yield return new(page.Id,b.Id,i,label+b.Text[Math.Max(start,i-24)..i]+"【"+find+"】"+b.Text[(i+find.Length)..Math.Min(i+find.Length+30,end)]);
    }

    public static Page Replace(Page page,string find,string replacement,Func<Guid,int,bool>? include=null)
    {
        ArgumentException.ThrowIfNullOrEmpty(find);
        Block Change(Block b)
        {
            var positions=Occurrences(b,find).Select(x=>x.Pos).Where(i=>include==null || include(b.Id,i)).ToArray();
            if (positions.Length==0) return b;
            if(b.Kind==BlockTypes.Sheet && replacement.IndexOfAny(['\r','\n','\t'])>=0)throw new InvalidDataException("Invalid cell text");
            if(b.Urls==null && b.Spans.Count==0 && b.References.Count==0)
            {
                var output=new StringBuilder();
                int start=0;
                foreach(var pos in positions)
                {
                    output.Append(b.Text,start,pos-start).Append(replacement);
                    start=pos+find.Length;
                }
                output.Append(b.Text,start,b.Text.Length-start);
                var text=output.ToString();
                if(b.Kind==BlockTypes.Sheet)
                {
                    var result=Sheet.Parse(text);
                    var prior=Sheet.Parse(b.Text);
                    for(int r=0;r<prior.Height;r++)
                    for(int c=0;c<prior.Width;c++)
                        if(!prior[r,c].StartsWith('=') && result[r,c].StartsWith('='))throw new InvalidDataException("Formula conversion");
                }
                return b with {Text=text};
            }
            foreach(var pos in positions.Reverse())
                b=b.Edit(b.Text.Remove(pos,find.Length).Insert(pos,replacement),pos);
            return b;
        }
        return page with {Title=Change(new Block(Guid.Empty,"title",page.Title)).Text,Blocks=page.Blocks.Select(Change).ToArray()};
    }

    public static IEnumerable<string> Shared(IEnumerable<Page> pages)
    {
        var list=pages.ToArray();
        if (list.Length==0) yield break;
        foreach(var f in list[0].Info.Facts.Where(x=>x.Target==null && x.Binding==null))
            if(list.All(p=>p.Info.Facts.Count(x=>x.Name==f.Name)==1 &&
                p.Info.Facts.Any(x=>x.Name==f.Name && x.Type==f.Type && x.Binding==null))) yield return f.Name;
    }

    public static Page Set(Page page,string key,string value)
    {
        var facts=page.Info.Facts.Select(f=>f.Name==key && f.Target==null && f.Binding==null ? f with {Value=value} : f).ToArray();
        if(facts.Any(f=>!f.Valid)) throw new InvalidDataException("Invalid property value");
        return page with { Data=page.Info with {Facts=facts} };
    }

    public static string Diff(Page before,Page after)
    {
        var diff=new StringBuilder();
        void Compare(string? a,string? b)
        {
            if (a==b) return;
            if(a!=null) diff.AppendLine("−  "+a);
            if(b!=null) diff.AppendLine("+  "+b);
        }
        Compare(before.Title,after.Title);
        var old=before.Blocks.ToDictionary(x=>x.Id);
        foreach(var block in after.Blocks)
        {
            old.Remove(block.Id,out var prior);
            Compare(prior?.Text,block.Text);
            if(prior!=null && prior.Text==block.Text && (prior.Done!=block.Done || prior.Kind!=block.Kind ||
                !prior.Spans.SequenceEqual(block.Spans))) diff.AppendLine("~ "+block.Text);
        }
        foreach(var removed in old.Values) Compare(removed.Text,null);
        Compare(before.Info.Kind,after.Info.Kind);
        Compare(before.Info.Categories,after.Info.Categories);
        Compare(before.Info.Canon,after.Info.Canon);
        foreach(var f in before.Info.Facts.Except(after.Info.Facts)) diff.AppendLine("− "+f.Name+"  "+f.Value);
        foreach(var f in after.Info.Facts.Except(before.Info.Facts)) diff.AppendLine("+ "+f.Name+"  "+f.Value);
        return diff.ToString();
    }
}
