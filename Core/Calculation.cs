using System.Globalization;

namespace Atrament.Core;

// One evaluation snapshot. References outside the open page are fetched on demand.
public sealed class Calculation(Func<Guid,Sheet?> resolve)
{
    private readonly Dictionary<Guid,Sheet?> sources=[];
    private readonly Dictionary<(Guid,int,int),decimal> cache=[];
    private readonly HashSet<(Guid,int,int)> visiting=[];
    private sealed class Fault(string code):Exception(code);
    private int budget;

    private Sheet Fetch(Guid id)
    {
        if (!sources.TryGetValue(id,out var sheet)) sources[id]=sheet=resolve(id);
        return sheet ?? throw new Fault("#REF!");
    }
    private static decimal Number(string value, bool literal = false)
    {
        var s = value.Trim();
        int lastComma = s.LastIndexOf(','), lastDot = s.LastIndexOf('.');
        if (lastComma >= 0 && lastDot >= 0)
            s = lastComma > lastDot ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        else if (!literal && (lastComma >= 0 || lastDot >= 0))
        {
            char separator = lastComma >= 0 ? ',' : '.';
            var parts = s.TrimStart('+','-').Split(separator);
            // Preserve existing decimal values when the application language changes.
            bool grouped = parts.Length > 2;
            if (grouped && parts[0].Length is >= 1 and <= 3 && parts[0] != "0" && parts.Skip(1).All(p => p.Length == 3))
                s = s.Replace(separator.ToString(), "");
            else if (lastComma >= 0) s = s.Replace(',', '.');
        }
        return decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var result)
            ? result : throw new Fault("#VALUE!");
    }

    public string Display(Guid sheet,int row,int col)
    {
        budget=25000;
        try
        {
            var raw=Fetch(sheet)[row,col];
            return raw.StartsWith('=') ? Evaluate(sheet,row,col).ToString("G29",CultureInfo.CurrentCulture) : raw;
        }
        catch (Fault f) { return f.Message; }
        catch (DivideByZeroException) { return "#DIV/0!"; }
        catch (OverflowException) { return "#NUM!"; }
        catch (IndexOutOfRangeException) { return "#REF!"; }
    }

    private decimal Evaluate(Guid id,int row,int col)
    {
        if (--budget<0 || visiting.Count>=80) throw new Fault("#LIMIT!");
        var key=(id,row,col);
        if (cache.TryGetValue(key,out var value)) return value;
        if (!visiting.Add(key)) throw new Fault("#CYCLE!");
        try
        {
            var sheet=Fetch(id);
            if (row<0 || row>=sheet.Height || col<0 || col>=sheet.Width) throw new Fault("#REF!");
            var raw=sheet[row,col];
            value=raw.StartsWith('=') ? new Parser(this,id,raw).Parse() :
                string.IsNullOrWhiteSpace(raw) ? 0 : Number(raw.Trim());
            return cache[key]=value;
        }
        finally { visiting.Remove(key); }
    }

    private sealed class Parser(Calculation engine,Guid current,string text)
    {
        private int at=1,depth;
        private char Peek=>at<text.Length ? text[at] : '\0';
        private void Skip() { while (char.IsWhiteSpace(Peek)) at++; }
        private bool Take(char c)
        {
            Skip();
            if (Peek!=c) return false;
            at++;
            return true;
        }
        private void Require(char c) { if (!Take(c)) throw new Fault("#FORMULA!"); }
        public decimal Parse()
        {
            var result=Expression();
            Skip();
            if (at!=text.Length) throw new Fault("#FORMULA!");
            return result;
        }

        private decimal Expression(int minimum=0)
        {
            if (++depth>32 || --engine.budget<0) throw new Fault("#LIMIT!");
            var left=Atom();
            while (true)
            {
                Skip();
                var op=Peek;
                string? cmp = null;
                if (op is '=' or '<' or '>')
                {
                    if (minimum > 0) break;
                    at++;
                    if ((op == '<' && Peek is '=' or '>') || (op == '>' && Peek == '=')) { cmp = "" + op + Peek; at++; }
                    else cmp = op.ToString();
                    var rhs = Expression(1);
                    left = (cmp switch
                    {
                        "=" => left == rhs,
                        "<>" => left != rhs,
                        "<" => left < rhs,
                        "<=" => left <= rhs,
                        ">" => left > rhs,
                        ">=" => left >= rhs,
                        _ => false
                    }) ? 1m : 0m;
                    continue;
                }
                var priority=op is '+' or '-' ? 1 : op is '*' or '/' ? 2 : -1;
                if (priority<minimum) break;
                at++;
                var right=Expression(priority+1);
                left=op switch { '+'=>left+right,'-'=>left-right,'*'=>left*right,_=>left/right };
            }
            depth--;
            return left;
        }

        private decimal Atom()
        {
            Skip();
            if (text.AsSpan(at).StartsWith("#REF!")) throw new Fault("#REF!");
            if (Take('-')) return -Expression(3);
            if (Take('+')) return Expression(3);
            if (Take('(')) { var n=Expression(); Require(')'); return n; }
            int begin=at;
            if (char.IsAsciiDigit(Peek) || Peek=='.')
            {
                while (char.IsAsciiDigit(Peek) || Peek=='.') at++;
                return Number(text[begin..at], literal:true);
            }
            while (char.IsAsciiLetter(Peek)) at++;
            if (at>begin+1)
            {
                var name=text[begin..at].ToUpperInvariant();
                Require('(');
                return Function(name);
            }
            at=begin;
            var cell=Reference(current);
            return engine.Evaluate(cell.Sheet,cell.Row,cell.Col);
        }

        private (Guid Sheet,int Row,int Col) Reference(Guid sheet)
        {
            if (Take('['))
            {
                int close=text.IndexOf(']',at);
                if (close<0 || !Guid.TryParse(text[at..close],out sheet)) throw new Fault("#REF!");
                at=close+1;
                Take('!');
            }
            Take('$');
            if (!char.IsAsciiLetter(Peek)) throw new Fault("#FORMULA!");
            int col=char.ToUpperInvariant(Peek)-'A';
            at++;
            Take('$');
            int start=at;
            while (char.IsAsciiDigit(Peek)) at++;
            if (!int.TryParse(text[start..at],out int row) || row<1 || row>Sheet.MaxRows) throw new Fault("#REF!");
            return (sheet,row-1,col);
        }

        // The inactive IF branch must not resolve cells or evaluate arithmetic.
        private void SkipBranch()
        {
            Skip();
            int start = at, level = 0;
            while (at < text.Length)
            {
                if (level == 0 && Peek is ',' or ';' or ')') break;
                if (Peek == '(') level++;
                if (Peek == ')') level--;
                at++;
            }
            if (at == start || level != 0) throw new Fault("#FORMULA!");
        }

        private decimal Function(string name)
        {
            if (name == "IF")
            {
                bool yes = Expression() != 0;
                if (!Take(',')) Require(';');
                decimal result = 0;
                if (yes) result = Expression(); else SkipBranch();
                if (!Take(',')) Require(';');
                if (yes) SkipBranch(); else result = Expression();
                Require(')');
                return result;
            }
            var values=new List<decimal>();
            do
            {
                Skip();
                int start=at;
                var range=false;
                if (Peek is '[' or '$' || (char.IsAsciiLetter(Peek) && at+1<text.Length && !char.IsAsciiLetter(text[at+1])))
                {
                    var a=Reference(current);
                    if (Take(':'))
                    {
                        var b=Reference(a.Sheet);
                        if (b.Sheet!=a.Sheet || b.Row<a.Row || b.Col<a.Col) throw new Fault("#REF!");
                        var sheet=engine.Fetch(a.Sheet);
                        if (b.Row>=sheet.Height || b.Col>=sheet.Width) throw new Fault("#REF!");
                        for (var r=a.Row;r<=b.Row;r++)
                        for (var c=a.Col;c<=b.Col;c++)
                        {
                            if (--engine.budget<0) throw new Fault("#LIMIT!");
                            if (string.IsNullOrWhiteSpace(sheet[r,c])) continue;
                            try { values.Add(engine.Evaluate(a.Sheet,r,c)); }
                            catch(Fault ex) when (ex.Message=="#VALUE!" && !sheet[r,c].StartsWith('=')) { }
                        }
                        range=true;
                    }
                }
                if (!range) { at=start; values.Add(Expression()); }
            } while (Take(',') || Take(';'));
            Require(')');
            return name switch
            {
                "SUM"=>values.Sum(),"COUNT"=>values.Count,
                "MIN"=>values.Count==0 ? 0 : values.Min(),"MAX"=>values.Count==0 ? 0 : values.Max(),
                "AVERAGE"=>values.Count==0 ? throw new Fault("#DIV/0!") : values.Average(),
                "ABS" when values.Count==1=>Math.Abs(values[0]),
                "ROUND" when values.Count is 1 or 2=>Math.Round(values[0], values.Count==2 ? Math.Clamp((int)values[1],0,12) : 0, MidpointRounding.AwayFromZero),
                "FLOOR" when values.Count==1=>Math.Floor(values[0]),
                "CEIL" or "CEILING" when values.Count==1=>Math.Ceiling(values[0]),
                "CLAMP" when values.Count==3=>Math.Clamp(values[0], Math.Min(values[1], values[2]), Math.Max(values[1], values[2])),
                _=>throw new Fault("#NAME?")
            };
        }
    }
}
