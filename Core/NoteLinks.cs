namespace Atrament.Core;

public sealed record LinkChoice(Target Target,string Label,string Path,string Kind,bool Exact,bool Create=false);
public sealed record MapNode(Guid Id,Guid Page,string Title,string Path,string Kind);
public sealed record MapEdge(Guid From,Guid To,bool Outline=false,bool Undirected=false);
public sealed record NoteMap(MapNode[] Nodes,MapEdge[] Edges)
{
    public NoteMap WithReferences(WorldIndex index,long? at)
    {
        var ids=Nodes.Where(n=>n.Kind=="page").Select(n=>n.Id).ToHashSet();
        var edges=Edges.ToHashSet();
        foreach(var e in index.Edges(at))
            if(ids.Contains(e.Origin) && ids.Contains(e.Destination))
                edges.Add(new(e.Origin,e.Destination,Undirected:e.Record.Binding?.Direction==Direction.Undirected));
        foreach(var entry in index.Entries.Values.Where(e=>ids.Contains(e.Id)))
            foreach(var f in entry.Info.Facts.Where(f=>f.Type==FieldType.Pages && index.Active(f,at)))
                foreach(var target in f.Binding?.Pages??[])
                    if(ids.Contains(target))edges.Add(new(entry.Id,target));
        return new(Nodes,edges.ToArray());
    }

    // Render category membership only after filtering so tags cannot expand a local graph.
    public NoteMap WithTags(WorldIndex index)
    {
        var tags=new Dictionary<string,MapNode>(StringComparer.CurrentCultureIgnoreCase);
        var edges=Edges.ToHashSet();
        foreach(var p in Nodes.Where(n=>n.Kind=="page"))
        {
            if(!index.Entries.TryGetValue(p.Id,out var entry))continue;
            foreach(var name in entry.Info.Categories.Split([',',';','\n'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
            {
                if(!tags.TryGetValue(name,out var tag))
                {
                    var id=Guid.NewGuid();
                    tags[name]=tag=new(id,id,"#"+name.TrimStart('#'),name,"tag");
                }
                edges.Add(new(p.Id,tag.Id,true));
            }
        }
        return new([..Nodes,..tags.Values],edges.ToArray());
    }

    // Distance is measured in note links. Expanding a note's outline never consumes a hop.
    public NoteMap Filter(Guid? root,int depth,bool orphans,HashSet<Guid>? matches=null)
    {
        var owners=Nodes.ToDictionary(n=>n.Id,n=>n.Page);
        var adjacent=new Dictionary<Guid,HashSet<Guid>>();
        void Add(Guid a,Guid b)
        {
            if(!adjacent.TryGetValue(a,out var set))adjacent[a]=set=[];
            set.Add(b);
        }
        foreach(var e in Edges.Where(e=>!e.Outline))
        {
            var a=owners[e.From];var b=owners[e.To];Add(a,b);Add(b,a);
        }
        var keep=owners.Values.Where(p=>(orphans || adjacent.ContainsKey(p) || p==root)
            && (matches==null || matches.Contains(p) || p==root)).ToHashSet();
        if(root is Guid id)
        {
            var seen=new HashSet<Guid>{id};
            var queue=new Queue<(Guid Page,int Distance)>();
            queue.Enqueue((id,0));
            while(queue.TryDequeue(out var item))
                if(item.Distance<depth && adjacent.TryGetValue(item.Page,out var targets))
                    foreach(var next in targets)
                        if(keep.Contains(next) && seen.Add(next))queue.Enqueue((next,item.Distance+1));
            keep.IntersectWith(seen);
        }
        return new(Nodes.Where(n=>keep.Contains(n.Page)).ToArray(),
            Edges.Where(e=>keep.Contains(owners[e.From]) && keep.Contains(owners[e.To])).ToArray());
    }
}

public sealed class NoteLinks
{
    internal sealed record Note(Guid Id,string Title,string Path,string[] Aliases);
    internal sealed record Part(Guid Id,Guid Page,string Text,string Kind,string Path,Guid Parent);
    private readonly Dictionary<Guid,Note> notes;
    private readonly Dictionary<Guid,Part> parts;
    private readonly List<(Guid Source,Guid Page,Guid? Block)> links;
    internal NoteLinks(Dictionary<Guid,Note> notes,Dictionary<Guid,Part> parts,List<(Guid,Guid,Guid?)> links)
        =>(this.notes,this.parts,this.links)=(notes,parts,links);

    public NoteMap Map(bool headings,bool files)
    {
        var nodes=notes.Values.Select(p=>new MapNode(p.Id,p.Id,p.Title,p.Path,"page")).ToList();
        var edges=new HashSet<MapEdge>();
        bool Show(Part b)=>headings && b.Kind==BlockTypes.Heading || files && b.Kind==BlockTypes.File;
        foreach(var b in parts.Values.Where(Show))
        {
            nodes.Add(new(b.Id,b.Page,b.Text,b.Path,b.Kind));
            edges.Add(new(headings?b.Parent:b.Page,b.Id,true));
        }
        Guid Anchor(Part b)=>Show(b)?b.Id:headings?b.Parent:b.Page;
        foreach(var (source,target,block) in links)
        {
            if(!parts.TryGetValue(source,out var from))continue;
            var to=block is Guid id && parts.TryGetValue(id,out var dest)?Anchor(dest):target;
            if(!notes.ContainsKey(to) && !parts.ContainsKey(to))continue;
            edges.Add(new(Anchor(from),to));
        }
        return new(nodes.ToArray(),edges.ToArray());
    }

    private static bool Same(string a,string b)=>a.Equals(b,StringComparison.CurrentCultureIgnoreCase) ||
        a.Equals(b,StringComparison.OrdinalIgnoreCase);
    private static bool Contains(string a,string b)=>a.Contains(b,StringComparison.CurrentCultureIgnoreCase) ||
        a.Contains(b,StringComparison.OrdinalIgnoreCase);
    public IEnumerable<LinkChoice> Find(Guid current,string query)
    {
        string name=query.Split('|',2)[0].Trim();
        int split=name.IndexOfAny(['#','^']);
        string page=split<0?name:name[..split].Trim();
        if(page.EndsWith(".md",StringComparison.OrdinalIgnoreCase) &&
            !notes.Values.Any(n=>Same(n.Title,page)||Same(n.Path,page)))page=page[..^3];
        bool Matches(Note n)=>Same(n.Path,page)||Same(n.Title,page)||n.Aliases.Any(a=>Same(a,page));
        if(split<0)
        {
            var results=notes.Values.Where(n=>Contains(n.Path,page)||n.Aliases.Any(a=>Contains(a,page)))
                .Select(n=>new LinkChoice(new(n.Id,Guid.Empty),n.Title,n.Path,"page",page!="" && Matches(n)))
                .OrderByDescending(x=>x.Exact).ThenByDescending(x=>x.Label.StartsWith(page,StringComparison.CurrentCultureIgnoreCase))
                .ThenBy(x=>x.Path).ToList();
            if(page.Length>0 && !results.Any(x=>x.Exact) && !page.Contains('/'))
                results.Insert(Math.Min(5,results.Count),new(new(Guid.Empty,Guid.Empty),page,page,"page",true,true));
            return results;
        }
        var suffix=name[split..];
        bool global=suffix.StartsWith("##")||suffix.StartsWith("^^");
        bool blocks=suffix.StartsWith('^')||suffix.StartsWith("#^");
        var term=suffix[(global||suffix.StartsWith("#^")?2:1)..].Trim();
        bool Eligible(Part b)=>global || (page=="" ? b.Page==current : Matches(notes[b.Page]));
        return parts.Values.Where(b=>Eligible(b) && b.Text.Length>0 && (blocks||b.Kind==BlockTypes.Heading) &&
                Contains(b.Path[(notes[b.Page].Path.Length+1)..],term))
            .Select(b=>{
                var trail=b.Path[(notes[b.Page].Path.Length+1)..];
                var label=(page=="" && !global?"":notes[b.Page].Title+"#")+b.Text;
                return new LinkChoice(new(b.Page,b.Id),label,b.Path,b.Kind,Same(b.Text,term)||Same(trail,term));
            }).OrderByDescending(x=>x.Exact);
    }

    private static readonly System.Text.RegularExpressions.Regex Markup=new(
        @"\[\[(?<wiki>[^\[\]\n]+)\]\]|\[(?<label>[^\[\]\n]+)\]\((?<relative>[^()\n]+)\)",
        System.Text.RegularExpressions.RegexOptions.NonBacktracking);

    // Never guess between duplicate titles, create pages on bulk paste or interpret literal code.
    public Block ResolveMarkup(Guid current,Block block)
    {
        if(!DocumentCommands.Convertible(block) || block.Layout?.Fence!=null)return block;
        foreach(var m in Markup.Matches(block.Text).Reverse())
        {
            int start=m.Index,end=m.Index+m.Length;
            if(start>0 && block.Text[start-1] is '\\' or '!' ||
                block.References.Any(l=>l.Start<end && l.End>start) ||
                block.Urls?.Any(l=>l.Start<end && l.End>start)==true ||
                block.Spans.Any(s=>s.Start<end && s.End>start && s.Style.HasFlag(StyleFlags.Code)))continue;
            var wiki=m.Groups["wiki"].Value;
            string query=wiki!=""?wiki:Uri.UnescapeDataString(m.Groups["relative"].Value);
            if(wiki=="" && (query.Contains(':') || query.StartsWith("//",StringComparison.Ordinal)))continue;
            if(query.StartsWith("./",StringComparison.Ordinal))query=query[2..];
            var matches=Find(current,query).Where(x=>x.Exact && !x.Create).Take(2).ToList();
            if(matches.Count!=1)continue;
            string? caption=wiki!=""?wiki.Split('|',2).ElementAtOrDefault(1):m.Groups["label"].Value;
            block=Insert(block,start,end,matches[0].Target,string.IsNullOrWhiteSpace(caption)?matches[0].Label:caption.Trim());
        }
        return block;
    }

    public static Block Insert(Block b,int start,int end,Target target,string label)
    {
        if(string.IsNullOrWhiteSpace(label) || start<0 || end<start || end>b.Text.Length ||
            target.Page==Guid.Empty || !DocumentCommands.Convertible(b))throw new ArgumentException();
        var middle=b.Text[start..end]==label?Paragraphs.Slice(b,start,end):Block.New().Edit(label);
        middle=middle with {Urls=null,Links=[new(0,label.Length,target.Page,target.Block==Guid.Empty?null:target.Block,target.Locator)]};
        var updated=Paragraphs.Concat(Paragraphs.Concat(Paragraphs.Slice(b,0,start),middle),Paragraphs.Slice(b,end,b.Text.Length));
        return updated with {MarkdownSource=null};
    }
}

public sealed partial class Workspace
{
    // One scoped snapshot. Do not load assets, spreadsheet data or the contents of other worlds.
    public NoteLinks NoteIndex(Page? draft=null,bool includeText=true,bool includeLinks=false)
    {
        var tree=List().ToDictionary(x=>x.Id);
        var pages=tree.Values.Where(x=>!x.Folder);
        var notes=new Dictionary<Guid,NoteLinks.Note>();
        var parts=new Dictionary<Guid,NoteLinks.Part>();
        var links=new List<(Guid,Guid,Guid?)>();
        var aliases=new Dictionary<Guid,string>();
        using(var cmd=Command("SELECT p.id,d.aliases FROM pages p JOIN details d ON d.page=p.id WHERE p.space=$w AND p.trashed=0",("$w",Space)))
        using(var rows=cmd.ExecuteReader())
            while(rows.Read())aliases[Guid.Parse(rows.GetString(0))]=rows.GetString(1);
        foreach(var p in pages)
        {
            var title=p.Id==draft?.Id?draft.Title:p.Title;
            var path=title;var seen=new HashSet<Guid>{p.Id};
            for(var parent=p.Parent;parent is Guid id && seen.Add(id) && tree.TryGetValue(id,out var owner);parent=owner.Parent)
                path=owner.Title+"/"+path;
            notes[p.Id]=new(p.Id,title,path,(aliases.GetValueOrDefault(p.Id)??"").Split([',',';','\n'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries));
        }
        var stack=new Stack<(int Level,Guid Id,string Path)>();
        Guid previous=Guid.Empty;
        void Add(Guid page,Guid id,string kind,string text,int level)
        {
            if(!notes.TryGetValue(page,out var note))return;
            if(previous!=page){stack.Clear();previous=page;}
            if(kind==BlockTypes.Heading)
                while(stack.Count>0 && stack.Peek().Level>=level)stack.Pop();
            var parent=stack.Count==0?(Id:page,Path:note.Path):(stack.Peek().Id,stack.Peek().Path);
            var path=parent.Path+"#"+text;
            parts[id]=new(id,page,text,kind,path,parent.Id);
            if(kind==BlockTypes.Heading)stack.Push((level,id,path));
        }
        using(var cmd=Command("""
            SELECT b.page,b.id,b.kind,CASE WHEN b.kind IN ('heading','file') OR ($text AND b.kind NOT IN ('sheet','results')) THEN b.content ELSE '' END,
            CASE WHEN b.kind='heading' THEN COALESCE(json_extract(b.presentation,'$.Level'),1) ELSE 1 END
            FROM blocks b JOIN pages p ON p.id=b.page WHERE p.space=$w AND p.trashed=0 ORDER BY b.page,b.position
            """,("$w",Space),("$text",includeText)))
        using(var rows=cmd.ExecuteReader())
            while(rows.Read())
            {
                var owner=Guid.Parse(rows.GetString(0));
                if(owner!=draft?.Id)Add(owner,Guid.Parse(rows.GetString(1)),rows.GetString(2),rows.GetString(3),rows.GetInt32(4));
            }
        if(includeLinks)
        {
            using var cmd=Command("""
                SELECT l.block,l.target,l.destination,b.page FROM text_links l JOIN blocks b ON b.id=l.block
                JOIN pages p ON p.id=b.page WHERE p.space=$w AND p.trashed=0
                """,("$w",Space));
            using var rows=cmd.ExecuteReader();
            while(rows.Read())
                if(Guid.Parse(rows.GetString(3))!=draft?.Id)
                    links.Add((Guid.Parse(rows.GetString(0)),Guid.Parse(rows.GetString(1)),rows.IsDBNull(2)?null:Guid.Parse(rows.GetString(2))));
        }
        if(draft!=null && notes.ContainsKey(draft.Id))
            foreach(var b in draft.Blocks)
            {
                Add(draft.Id,b.Id,b.Kind,b.Kind is BlockTypes.Sheet or BlockTypes.Query?"":b.Text,b.Layout?.Level??1);
                if(includeLinks)foreach(var link in b.References)links.Add((b.Id,link.Target,link.Destination));
            }
        return new(notes,parts,links);
    }

    public Page CreateLinkedNote(Page source,int index,int start,int end,string title,string label)
    {
        if(source.ReadOnly || string.IsNullOrWhiteSpace(title))throw new InvalidOperationException();
        var note=Page.New() with {Title=title};
        var blocks=source.Blocks.ToArray();
        blocks[index]=NoteLinks.Insert(blocks[index],start,end,new(note.Id,Guid.Empty),label);
        using var tx=db.BeginTransaction();
        WritePage(note,null,tx);
        var saved=WritePage(source with {Blocks=blocks},null,tx);
        tx.Commit();
        return saved;
    }
}

