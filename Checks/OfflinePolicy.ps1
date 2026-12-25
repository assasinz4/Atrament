$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$approved = @('Microsoft.Data.Sqlite.Core','SQLite3MC.PCLRaw.bundle','Avalonia.Desktop','Avalonia.Themes.Fluent','Avalonia.Fonts.Inter','WeCantSpell.Hunspell','Docnet.Core','HtmlAgilityPack')
foreach ($project in 'Core','Desktop','Cli') {
    $folder = Join-Path $root $project
    [xml]$xml = Get-Content -Raw -LiteralPath (Join-Path $folder "$project.csproj")
    foreach ($package in $xml.Project.ItemGroup.PackageReference) {
        if ($package.Include -and $package.Include -notin $approved) { throw "Review new runtime dependency: $($package.Include)" }
    }
    $files = Get-ChildItem -LiteralPath $folder -Recurse -File | Where-Object FullName -NotMatch '[\\/](obj|bin)[\\/]'
    $models = $files | Where-Object Extension -In '.onnx','.gguf','.safetensors','.tflite','.pt'
    if ($models) { throw 'Unexpected model payload' }
    $hits = $files | Where-Object Extension -In '.cs','.axaml' | Select-String -Pattern 'HttpClient|System\.Net\.|WebSocket|OpenAI|Ollama|Anthropic|OnnxRuntime|SemanticKernel|Microsoft\.ML\b|LLamaSharp|https?://' |
        Where-Object { -not ($_.Filename -eq 'UpdateSource.cs' -and $_.Line.Trim() -eq 'private static readonly HttpClient Client=new(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false})') -and $_.Line -notmatch '^\s*XNamespace \w+="http://(www\.idpf\.org/2007/(opf|ops)|purl\.org/dc/elements/1\.1/|www\.w3\.org/1999/xhtml)";\s*$' -and
            $_.Line -notmatch '^\s*private static readonly XNamespace [WXPRT]="http://schemas\.openxmlformats\.org/((wordprocessingml|spreadsheetml)/2006/main|officeDocument/2006/relationships|package/2006/(relationships|content-types))";\s*$' }
    if ($hits) { throw "Review networking or model reference: $hits" }
}
Write-Output 'PASS restricted update transport, application source model checks and direct runtime dependency allowlist'
