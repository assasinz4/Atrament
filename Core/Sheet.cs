namespace Atrament.Core;

public sealed class Sheet
{
    public const int MaxRows=500, MaxColumns=26;
    private readonly string[][] rows;
    public int Height=>rows.Length;
    public int Width=>rows[0].Length;
    public Sheet(int height=6,int width=4)
    {
        if (height is <1 or >MaxRows || width is <1 or >MaxColumns) throw new InvalidDataException();
        rows=Enumerable.Range(0,height).Select(_=>Enumerable.Repeat("",width).ToArray()).ToArray();
    }
    public static Sheet Parse(string text)
    {
        if (text=="") return new Sheet();
        var lines=text.Split('\n');
        var grid=new Sheet(lines.Length,lines[0].Split('\t').Length);
        for(int i=0;i<lines.Length;i++)
        {
            var cells=lines[i].Split('\t');
            if (cells.Length!=grid.Width || cells.Any(c=>c.Length>2048 || c.Contains('\r'))) throw new InvalidDataException();
            grid.rows[i]=cells;
        }
        return grid;
    }
    public string this[int row,int column]
    {
        get=>rows[row][column];
        set
        {
            if (value.IndexOfAny(['\t','\r','\n'])>=0 || value.Length>2048) throw new InvalidDataException();
            rows[row][column]=value;
        }
    }

    public Sheet Expand(bool addRow)
    {
        var next=new Sheet(Height+(addRow?1:0),Width+(addRow?0:1));
        for (int r=0;r<Height;r++) Array.Copy(rows[r],next.rows[r],Width);
        return next;
    }

    public Sheet InsertRow(int at)
    {
        if (at < 0 || at > Height || Height >= MaxRows) throw new InvalidDataException();
        var next = new Sheet(Height + 1, Width);
        for (int r = 0; r < Height; r++)
        {
            int dst = r >= at ? r + 1 : r;
            for (int c = 0; c < Width; c++) next.rows[dst][c] = ShiftFormula(rows[r][c], rowIndex: at, rowDelta: 1, colIndex: -1, colDelta: 0);
        }
        return next;
    }

    public Sheet DeleteRow(int at)
    {
        if (Height <= 1 || at < 0 || at >= Height) throw new InvalidDataException();
        var next = new Sheet(Height - 1, Width);
        for (int r = 0, dst = 0; r < Height; r++)
        {
            if (r == at) continue;
            for (int c = 0; c < Width; c++) next.rows[dst][c] = ShiftFormula(rows[r][c], rowIndex: at, rowDelta: -1, colIndex: -1, colDelta: 0);
            dst++;
        }
        return next;
    }

    public Sheet InsertColumn(int at)
    {
        if (at < 0 || at > Width || Width >= MaxColumns) throw new InvalidDataException();
        var next = new Sheet(Height, Width + 1);
        for (int r = 0; r < Height; r++)
        for (int c = 0; c < Width; c++)
        {
            int dst = c >= at ? c + 1 : c;
            next.rows[r][dst] = ShiftFormula(rows[r][c], rowIndex: -1, rowDelta: 0, colIndex: at, colDelta: 1);
        }
        return next;
    }

    public Sheet DeleteColumn(int at)
    {
        if (Width <= 1 || at < 0 || at >= Width) throw new InvalidDataException();
        var next = new Sheet(Height, Width - 1);
        for (int r = 0; r < Height; r++)
        for (int c = 0, dst = 0; c < Width; c++)
        {
            if (c == at) continue;
            next.rows[r][dst++] = ShiftFormula(rows[r][c], rowIndex: -1, rowDelta: 0, colIndex: at, colDelta: -1);
        }
        return next;
    }

    private static string ShiftFormula(string cell, int rowIndex, int rowDelta, int colIndex, int colDelta)
    {
        if (!cell.StartsWith('=')) return cell;
        // Match a whole range so a qualified first endpoint also protects its second endpoint.
        const string address = @"\$?[A-Za-z]\$?[1-9][0-9]*";
        const string qualified = @"(?:\[[^\]]+\]!?\s*)?";
        var pattern = $@"(?<![A-Za-z0-9_$!])(?<a>{qualified}{address})\b(?:\s*:\s*(?<b>{qualified}{address})\b)?";
        return System.Text.RegularExpressions.Regex.Replace(cell, pattern, m =>
        {
            if (m.Value.Contains('[')) return m.Value;
            bool row = rowDelta != 0;
            int at = row ? rowIndex : colIndex, delta = row ? rowDelta : colDelta;
            int Index(string token) => row
                ? (int.TryParse(token.TrimStart('$')[1..].TrimStart('$'), out int n) ? n - 1 : -1)
                : char.ToUpperInvariant(token.TrimStart('$')[0]) - 'A';
            string Write(string token, int i)
            {
                if (i < 0 || i >= (row ? MaxRows : MaxColumns)) return "#REF!";
                int letter = token[0] == '$' ? 1 : 0;
                return row ? token[..(letter + (token[letter + 1] == '$' ? 2 : 1))] + (i + 1)
                    : token[..letter] + (char)('A' + i) + token[(letter + 1)..];
            }
            var a = m.Groups["a"].Value;
            int start = Index(a);
            if (!m.Groups["b"].Success)
                return delta < 0 && start == at ? "#REF!" : Write(a, start >= at ? start + delta : start);
            var b = m.Groups["b"].Value;
            int end = Index(b);
            if (delta < 0 && start == at && end == at) return "#REF!";
            if (start > at || start == at && delta > 0) start += delta;
            if (end >= at) end += delta;
            return Write(a,start) + ":" + Write(b,end);
        });
    }

    public override string ToString()=>string.Join("\n",rows.Select(row=>string.Join('\t',row)));
    public static string Address(int row,int col)=>$"{(char)('A'+col)}{row+1}";
}

public sealed partial class Workspace
{
    public Sheet? LoadSheet(Guid id)
    {
        using var cmd=Command("""
            WITH RECURSIVE chain(id) AS (
                SELECT $id UNION SELECT r.retained FROM block_redirects r JOIN chain c ON r.retired=c.id
            )
            SELECT b.content FROM chain c JOIN blocks b ON b.id=c.id JOIN pages p ON p.id=b.page
            WHERE b.kind='sheet' AND NOT p.trashed AND p.space=$world AND NOT EXISTS(
                SELECT 1 FROM block_redirects r WHERE r.retired=c.id)
            """,("$id",id.ToString()),("$world",Space));
        return cmd.ExecuteScalar() is string content ? Sheet.Parse(content) : null;
    }

    public List<(Guid Id,string Title)> Sheets()
    {
        using var cmd=Command("SELECT b.id,p.title FROM blocks b JOIN pages p ON p.id=b.page WHERE b.kind='sheet' AND NOT p.trashed AND p.space=$world ORDER BY p.title,b.position",("$world",Space));
        using var rows=cmd.ExecuteReader();
        var items=new List<(Guid,string)>();
        while(rows.Read()) items.Add((Guid.Parse(rows.GetString(0)),rows.GetString(1)));
        return items;
    }
}
