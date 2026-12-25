using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atrament;

internal record UpdateSettings(string Source="",string PublicKey="",string Channel="Preview",bool Automatic=false)
{
    public bool Ready=>Source.Length>0 && PublicKey.Length>0;
}
internal record Release(string Version,string Channel,string File,string Sha256,string Notes);
internal record Catalog(byte[] Payload,byte[] Signature,Release[] Releases);
internal record Installed(string Directory,string Version,string Channel);

internal static class UpdateSource
{
    private const int PackageLimit=512*1024*1024;
    private static readonly HttpClient Client=new(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false})
        {Timeout=TimeSpan.FromMinutes(4)};
    internal static string Root=>Path.Combine(Preferences.Folder,"releases");
    private static string Pointer=>Path.Combine(Root,"installed.json");
    private static Version Current=>typeof(Shell).Assembly.GetName().Version!;

    private static async Task<byte[]> Fetch(string source,string file,int max,CancellationToken ct)
    {
        if(!Regex.IsMatch(file,@"\A[A-Za-z0-9][A-Za-z0-9._-]{0,140}\z"))throw new InvalidDataException("Invalid release file");
        if(Path.IsPathFullyQualified(source))
        {
            using var input=File.OpenRead(Path.Combine(source,file));
            if(input.Length>max)throw new InvalidDataException("Release size");
            var result=new byte[input.Length];await input.ReadExactlyAsync(result,ct);return result;
        }
        var uri=new Uri(source.TrimEnd('/')+"/",UriKind.Absolute);
        if(uri.Scheme!=Uri.UriSchemeHttps || uri.Query!="" || uri.Fragment!="" || uri.UserInfo!="")throw new InvalidDataException("HTTPS required");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        using var response=await Client.GetAsync(new Uri(uri,file),HttpCompletionOption.ResponseHeadersRead,timeout.Token);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength>max)throw new InvalidDataException("Release size");
        using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);
        using var output=new MemoryStream();
        var buffer=new byte[65536];
        while(true)
        {
            int n=await stream.ReadAsync(buffer,timeout.Token);
            if(n==0)break;
            if(output.Length+n>max)throw new InvalidDataException("Release size");
            output.Write(buffer,0,n);
        }
        return output.ToArray();
    }

    private static Catalog Verify(UpdateSettings settings,byte[] raw,byte[] signature)
    {
        using var key=ECDsa.Create();
        if(!settings.PublicKey.StartsWith("-----BEGIN PUBLIC KEY-----",StringComparison.Ordinal))throw new InvalidDataException("Public PEM required");
        key.ImportFromPem(settings.PublicKey);
        if(key.KeySize!=256 || !key.VerifyData(raw,signature,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new CryptographicException("Invalid publisher signature");
        var releases=JsonSerializer.Deserialize<Release[]>(raw)??throw new InvalidDataException();
        foreach(var r in releases)
            if(r.Channel is not ("Stable" or "Preview") || !Version.TryParse(r.Version,out var v) || v.Build<0 ||
                !r.File.EndsWith(".zip",StringComparison.OrdinalIgnoreCase) || Convert.FromHexString(r.Sha256).Length!=32 || r.Notes==null)
                throw new InvalidDataException("Invalid release manifest");
        return new(raw,signature,releases);
    }

    internal static async Task<Catalog> Check(UpdateSettings settings,CancellationToken ct=default)
    {
        var raw=await Fetch(settings.Source,"catalog.json",1024*1024,ct);
        var sig=await Fetch(settings.Source,"catalog.sig",128,ct);
        return Verify(settings,raw,sig);
    }
    private static Version Number(Release r)
    {
        var v=Version.Parse(r.Version);
        return new(v.Major,v.Minor,v.Build,Math.Max(v.Revision,0));
    }
    internal static IEnumerable<Release> Available(Catalog catalog,UpdateSettings settings)=>
        catalog.Releases.Where(r=>r.Channel==settings.Channel && Number(r)>Current).OrderByDescending(Number);

    private static void Unpack(byte[] bytes,Release release,string root,bool verifyOnly)
    {
        if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),Convert.FromHexString(release.Sha256)))
            throw new CryptographicException("Package digest mismatch");
        using var archive=new ZipArchive(new MemoryStream(bytes));
        if(archive.Entries.Count>10000 || archive.Entries.Sum(e=>e.Length)>1536L*1024*1024)throw new InvalidDataException("Archive limit");
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries)
        {
            var name=entry.FullName.Replace('\\','/');
            if(name.EndsWith('/'))continue;
            if(name.Split('/').Any(p=>p is "" or "." or ".." || p.EndsWith('.') || p.EndsWith(' ') || p.Contains(':') ||
                p.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || Regex.IsMatch(p,@"^(con|aux|nul|prn|com[1-9]|lpt[1-9])(\.|$)",RegexOptions.IgnoreCase)))
                throw new InvalidDataException("Illegal package path");
            string dest=Path.GetFullPath(Path.Combine(root,name));
            if(!dest.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !paths.Add(dest))
                throw new InvalidDataException("Duplicate or unsafe package entry");
            using var content=entry.Open();
            if(verifyOnly)
            {
                using var existing=File.OpenRead(dest);
                if(!SHA256.HashData(content).SequenceEqual(SHA256.HashData(existing)))throw new InvalidDataException("Modified installation");
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                using var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write);
                content.CopyTo(output);
            }
        }
        foreach(var name in new[]{"Atrament.exe","Atrament.dll","Core.dll","Atrament.runtimeconfig.json","Atrament.deps.json"})
            if(!paths.Contains(Path.Combine(root,name)))throw new InvalidDataException("Incomplete release");
        if(verifyOnly && Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Any(p=>!paths.Contains(p)))
            throw new InvalidDataException("Unexpected files in installation");
    }

    internal static async Task Install(UpdateSettings settings,Catalog catalog,Release release,CancellationToken ct=default)
    {
        var verified=Verify(settings,catalog.Payload,catalog.Signature);
        if(!Available(verified,settings).Contains(release))throw new InvalidDataException("Ineligible release");
        var bytes=await Fetch(settings.Source,release.File,PackageLimit,ct);
        var id=Guid.NewGuid().ToString("N");
        var directory=Path.Combine(Root,id);
        Directory.CreateDirectory(directory);
        var app=Path.Combine(directory,"app");
        await Task.Run(()=>Unpack(bytes,release,app,false),ct);
        await File.WriteAllBytesAsync(Path.Combine(directory,"package.zip"),bytes,ct);
        await File.WriteAllBytesAsync(Path.Combine(directory,"catalog.json"),catalog.Payload,ct);
        await File.WriteAllBytesAsync(Path.Combine(directory,"catalog.sig"),catalog.Signature,ct);
        var tmp=Path.Combine(directory,"activation.tmp");
        await File.WriteAllTextAsync(tmp,JsonSerializer.Serialize(new Installed(id,release.Version,release.Channel)),ct);
        File.Move(tmp,Pointer,true);
    }

    internal static string? InstalledExecutable(UpdateSettings? settings)
    {
        if(settings==null || !settings.Ready || !File.Exists(Pointer))return null;
        var record=JsonSerializer.Deserialize<Installed>(File.ReadAllText(Pointer))!;
        var dir=Path.Combine(Root,Guid.ParseExact(record.Directory,"N").ToString("N"));
        var app=Path.Combine(dir,"app");
        if(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Equals(app,StringComparison.OrdinalIgnoreCase))return null;
        var catalog=Verify(settings,File.ReadAllBytes(Path.Combine(dir,"catalog.json")),File.ReadAllBytes(Path.Combine(dir,"catalog.sig")));
        var release=catalog.Releases.Single(x=>x.Channel==record.Channel && x.Version==record.Version);
        if(Number(release)<=Current)return null;
        Unpack(File.ReadAllBytes(Path.Combine(dir,"package.zip")),release,app,true);
        return Path.Combine(app,"Atrament.exe");
    }
}
