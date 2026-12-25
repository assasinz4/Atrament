using System.Text;
using System.Text.Encodings.Web;

namespace Atrament.Core;

public sealed partial class Workspace
{
    public string Wiki(ISet<Guid> selection,int milestone)
    {
        static string H(string text)=>HtmlEncoder.Default.Encode(text);
        var allowed=Index().Entries.Values.Where(e=>selection.Contains(e.Id) && e.Meta.Publish &&
            (e.Meta.Reveal??0)<=milestone).OrderBy(e=>e.Title).ToDictionary(x=>x.Id);
        if (allowed.Count==0) throw new InvalidOperationException("No eligible pages");
        var html=new StringBuilder("""
            <!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>Atrament</title><style>
            body{margin:4rem auto;max-width:46rem;padding:0 1.5rem;color:#25292e;background:#faf9f5;font:18px/1.65 Georgia,serif}
            nav{display:flex;flex-wrap:wrap;gap:1rem}a{color:#315988}article{margin:4rem 0;border-top:1px solid #abb6bf}
            p,blockquote,h2{white-space:pre-wrap;overflow-wrap:anywhere}blockquote{border-left:3px solid #759ac6;padding-left:1rem}
            </style></head><body><nav>
            """);
        foreach(var e in allowed.Values) html.Append($"<a href=\"#p{e.Id:N}\">{H(e.Title)}</a>");
        html.Append("</nav>");
        foreach(var e in allowed.Values)
        {
            html.Append($"<article id=\"p{e.Id:N}\"><h1>{H(e.Title)}</h1>");
            foreach(var block in Load(e.Id).Blocks)
            {
                string? tag=block.Kind switch {BlockTypes.Paragraph=>"p",BlockTypes.Heading=>"h2",BlockTypes.Quote=>"blockquote",_=>null};
                if (tag!=null) html.Append($"<{tag}>{H(block.Text)}</{tag}>");
            }
            foreach (var fact in e.Info.Facts)
                if (fact.Target is Guid id && allowed.TryGetValue(id,out var to) && fact.Binding?.Reveal is int reveal &&
                    reveal<=milestone && fact.Perspective=="" && fact.Binding.Geometry==null)
                    html.Append($"<p>{H(fact.Name)} · <a href=\"#p{id:N}\">{H(to.Title)}</a></p>");
            html.Append("</article>");
        }
        return html.Append("</body></html>").ToString();
    }
}
