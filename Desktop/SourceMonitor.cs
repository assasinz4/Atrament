using Avalonia.Platform.Storage;
using System.Security.Cryptography;
using System.Text.Json;

namespace Atrament;

// Source paths are device preferences. Never read a path supplied by the workspace.
internal static class SourceMonitor
{
    private static string Registry=>Path.Combine(Preferences.Folder,"file-links.json");
    private static Dictionary<string,string> Read()=>File.Exists(Registry)
        ? JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Registry))??[] : [];

    public static string Key(Workspace work,Block block)=>work.Id+"/"+block.Id;
    public static string? Lookup(string key)=>Read().GetValueOrDefault(key);

    public static void Set(string key,string? path)
    {
        var paths=Read();
        if (path==null) paths.Remove(key);
        else paths[key]=Path.GetFullPath(path);
        var temp=Registry+"."+Guid.NewGuid()+".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(paths));
        File.Move(temp,Registry,true);
    }

    public static async Task<string> Check(string path,string? expected)
    {
        try
        {
            if (!File.Exists(path)) return "sourceMissing";
            await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,true);
            if (stream.Length>Workspace.MaxAssetBytes) return "sourceChanged";
            var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream));
            return hash==expected ? "sourceSame" : "sourceChanged";
        }
        catch(IOException){return "sourceMissing";}
        catch(UnauthorizedAccessException){return "sourceMissing";}
    }
}

internal sealed partial class Shell
{
    private readonly List<(Block File,TextBlock Label,string Path)> watched=[];
    private async void CheckSources()
    {
        var stamp=generation;
        foreach(var (file,label,path) in watched.ToArray())
        {
            var key=await SourceMonitor.Check(path,file.Asset);
            if(stamp!=generation) return;
            label.Text=t[key];
            label.Foreground=key=="sourceSame" ? Muted : Accent;
        }
    }
    private async void LinkFile(Block block,string key)
    {
        var owner=work;
        try
        {
            var pick=(await StorageProvider.OpenFilePickerAsync(new(){Title=t["watch"]})).FirstOrDefault();
            if(pick?.TryGetLocalPath() is not string path || owner!=work) return;
            if (await SourceMonitor.Check(path,block.Asset)!="sourceSame") { Error(t["wrongFile"]);return; }
            if (owner!=work) return;
            SourceMonitor.Set(key,path);
            ShowEditor();
        }
        catch(Exception ex){Error(ex.Message);}
    }
}
