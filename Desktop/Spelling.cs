using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using WeCantSpell.Hunspell;

namespace Atrament;

internal sealed record WordRange(int Start,int Length,string Text)
{
    public int End=>Start+Length;
}

internal sealed class Spelling
{
    private static readonly Regex Tokens=new(@"\p{L}[\p{L}\p{M}]*(?:['’][\p{L}\p{M}]+)*",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    private static readonly ConcurrentDictionary<string,Lazy<Task<WordList>>> Dictionaries=new();
    private readonly ConcurrentDictionary<string,byte> ignored=new();
    private readonly ConcurrentDictionary<string,byte> personal=new();
    private readonly CultureInfo culture;
    private readonly string file;
    private readonly string language;

    internal Spelling(string code)
    {
        language=code is "tr" or "en" ? code : "off";
        culture=CultureInfo.GetCultureInfo(language=="tr"?"tr-TR":"en-US");
        file=Path.Combine(Preferences.Folder,"words-"+language+".txt");
        if (File.Exists(file)) foreach(var word in File.ReadLines(file)) personal[Key(word.Trim())]=0;
    }
    internal bool Enabled=>language!="off";
    private string Key(string text)=>text.Replace('’','\'').Normalize().ToLower(culture);
    private Task<WordList> Load()=>Dictionaries.GetOrAdd(language,lang=>new Lazy<Task<WordList>>(()=>
        Task.Run(()=>WordList.CreateFromFiles(Path.Combine(AppContext.BaseDirectory,"Dictionaries",lang,"index.dic"))))).Value;

    internal void Accept(string word,bool save)
    {
        var key=Key(word);
        if(!save) { ignored[key]=0;return; }
        if(personal.ContainsKey(key)) return;
        Directory.CreateDirectory(Preferences.Folder);
        File.AppendAllText(file,key+Environment.NewLine);
        personal[key]=0;
    }

    internal async Task<WordRange[]> Check(string text,CancellationToken token)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(text)) return [];
        var dictionary=await Load().WaitAsync(token).ConfigureAwait(false);
        return await Task.Run(()=>
        {
            List<WordRange> errors=[];
            foreach(Match match in Tokens.Matches(text))
            {
                token.ThrowIfCancellationRequested();
                if(match.Length>80) continue;
                var key=Key(match.Value);
                if (personal.ContainsKey(key) || ignored.ContainsKey(key)) continue;
                var spelling=match.Value.Replace('’','\'').Normalize();
                if(!dictionary.Check(spelling) && !dictionary.Check(key))
                    errors.Add(new(match.Index,match.Length,match.Value));
            }
            return errors.ToArray();
        },token).ConfigureAwait(false);
    }

    internal async Task<string[]> Suggestions(string word)
    {
        if(!Enabled) return [];
        var dictionary=await Load().ConfigureAwait(false);
        return await Task.Run(()=>dictionary.Suggest(word.Replace('’','\'')).Take(6).ToArray()).ConfigureAwait(false);
    }
}
