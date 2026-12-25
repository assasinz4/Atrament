using System.Text.RegularExpressions;

namespace Atrament.Core;

public static class BlockTypes
{
    public const string Paragraph = "paragraph", Heading = "heading", Task = "task", Quote = "quote";
    public const string Markdown="markdown", File="file";
    public const string Sheet="sheet",Reference="reference",Query="results";
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly([Paragraph, Heading, Task, Quote, Markdown, File, Sheet]);
    private static readonly Regex CustomKindPattern = new(@"^(?:serein|ext)\.[a-z][a-z0-9._-]{1,60}$", RegexOptions.NonBacktracking);

    public static bool IsKnown(string kind) => All.Contains(kind) || kind is Reference or Query;
    public static bool IsCustom(string kind) => !string.IsNullOrEmpty(kind) && CustomKindPattern.IsMatch(kind);

    public static void Validate(Block block)
    {
        bool custom = IsCustom(block.Kind);
        if (block.Id == Guid.Empty || (!IsKnown(block.Kind) && !custom) || block.Text is null ||
            (block.Kind==Reference && block.References.Count!=1) ||
            (block.Done && block.Kind != Task) || (block.Kind==File)!=(block.Asset!=null) ||
            ((block.Kind is Markdown or File or Sheet || custom) && block.Spans.Count!=0) ||
            (custom && block.References.Count!=0))
            throw new InvalidDataException($"Invalid block {block.Id} ({block.Kind})");
        if(block.Kind==Query) TableQuery.Parse(block.Text);
        if(block.CellStyles!=null && (block.Kind!=Sheet || block.CellStyles.Any(s=>s.Row<0 || s.Row>=Atrament.Core.Sheet.MaxRows ||
            s.Column<0 || s.Column>=Atrament.Core.Sheet.MaxColumns || (int)s.Style is <0 or >31)))throw new InvalidDataException();
        block.Layout?.Validate();
        Formatting.Check(block);
        InlineLinks.Validate(block);
        if (block.Kind==Sheet) Atrament.Core.Sheet.Parse(block.Text);
    }
}

public sealed record CellStyle(int Row,int Column,StyleFlags Style);
public sealed record Block(Guid Id, string Kind, string Text, bool Done = false, SpanStyle[]? Styles=null, string? Asset=null,TextLink[]? Links=null,UrlSpan[]? Urls=null,CellStyle[]? CellStyles=null, Presentation? Layout=null,string? MarkdownSource=null)
{
    public IReadOnlyList<TextLink> References=>Links??Array.Empty<TextLink>();
    public IReadOnlyList<SpanStyle> Spans => Styles ?? Array.Empty<SpanStyle>();
    public static Block New(string kind = BlockTypes.Paragraph) => new(Guid.NewGuid(), kind, "");
}

public sealed record Page(Guid Id, string Title, long Revision, bool Starred, bool Trashed,
    IReadOnlyList<Block> Blocks,Guid? Parent=null,Details? Data=null,bool Locked=false,bool Folder=false)
{
    public bool ReadOnly=>Trashed || Locked;
    public Details Info=>Data ?? Details.Empty;
    public static Page New() => new(Guid.NewGuid(), "", 0, false, false, [Block.New()]);
}

public sealed record PageInfo(Guid Id, string Title, bool Starred, Guid? Parent=null,long Ordering=0,bool Locked=false,bool Folder=false);
public enum View { Pages, Favorites, Trash, Entities, Linked, Tasks }
