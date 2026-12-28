param([switch]$SkipBuild, [string]$PublishDirectory)

$ErrorActionPreference = 'Stop'
if (!$PublishDirectory) {
    if ($SkipBuild) { throw 'Specify the existing publish directory with -PublishDirectory.' }
    $PublishDirectory = Join-Path $PSScriptRoot "bin/publish-$([guid]::NewGuid())"
}
if (!$SkipBuild) {
    if (Test-Path $PublishDirectory) { throw 'Use a fresh publish directory.' }
    dotnet publish "$PSScriptRoot/OnlineExam.Functions.csproj" -c Release -o $PublishDirectory
    if ($LASTEXITCODE) { throw 'Function publish failed.' }
}

$root = (Resolve-Path -LiteralPath $PublishDirectory).Path
$app = 'OnlineExam.Functions'
foreach ($file in 'host.json','worker.config.json','extensions.json',"$app.dll","$app.runtimeconfig.json","$app.deps.json") {
    if (!(Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) { throw "Missing $file" }
}
$runtime = Get-Content "$root/$app.runtimeconfig.json" -Raw | ConvertFrom-Json
if ($runtime.runtimeOptions.tfm -ne 'net11.0') { throw 'Unexpected runtime.' }
$worker = (Get-Content "$root/worker.config.json" -Raw | ConvertFrom-Json).description
if ($worker.language -ne 'dotnet-isolated' -or $worker.defaultWorkerPath -ne "$app.dll" -or
    $worker.workerIndexing -ne 'true') { throw 'Unexpected isolated worker configuration.' }
$unexpected = Get-ChildItem -LiteralPath $root -File -Recurse -Force |
    Where-Object Name -Match '^(local\.settings.*|appsettings.*|\.env.*|.*\.(pfx|pem|pubxml|publishsettings)|OnlineExamSystem\.dll)$'
if ($unexpected) { throw "Unexpected files in publish output: $($unexpected.Name)" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $PSScriptRoot "bin/$app-net11.zip"
$tempZip = "$zip.$([guid]::NewGuid())"
[IO.Compression.ZipFile]::CreateFromDirectory($root, $tempZip)
$archive = [IO.Compression.ZipFile]::OpenRead($tempZip)
try {
    if (!$archive.GetEntry('host.json')) { throw 'host.json must be at the archive root.' }
    if (!($archive.Entries.FullName -like '.azurefunctions/*')) { throw 'Missing Functions extension files.' }
    "Verified package layout with $($archive.Entries.Count) entries."
} finally { $archive.Dispose() }
Move-Item -LiteralPath $tempZip -Destination $zip -Force
Get-FileHash -LiteralPath $zip | Format-List Path, Hash
