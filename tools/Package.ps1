param([switch]$Offline)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$root = (Get-Location).Path
$out = Join-Path $root 'release\alpha'
$dest = Join-Path $out 'SwissCut'
if (Test-Path -LiteralPath $dest) {
    $previous = Join-Path $root ('work\alpha-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path (Split-Path -Parent $previous) -Force | Out-Null
    if ((Resolve-Path -LiteralPath $dest).Path -ne "$root\release\alpha\SwissCut") { throw 'Unexpected staging path' }
    Move-Item -LiteralPath $dest -Destination $previous
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$restore = @()
if ($Offline) { $restore = @('--source','.') }
foreach ($project in @('SwissCut.csproj','tools\Automation\SwissCut.Cli.csproj')) {
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:UseSharedCompilation=false -p:DebugType=None -p:DebugSymbols=false @restore -o $dest -v:q
    if ($LASTEXITCODE) { throw "Publish failed for $project" }
}
$lic = Join-Path $dest 'Licenses'
New-Item -ItemType Directory -Path $lic -Force | Out-Null
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
$assets = Get-Content -Raw obj/project.assets.json | ConvertFrom-Json
foreach ($name in @('Microsoft.WindowsDesktop.App.Runtime.win-x64','Microsoft.NETCore.App.Runtime.win-x64')) {
    $pack = $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies | Where-Object name -eq $name | Select-Object -First 1
    if (!$pack) { throw "No pack version for $name" }
    $version = $pack.version.TrimStart('[').Split(',')[0]
    $base = Join-Path $packages "$name\$version"
    if ($name -like '*WindowsDesktop*') {
        Copy-Item -LiteralPath "$base\LICENSE" -Destination "$lic\WPF.txt"
    } else {
        Copy-Item -LiteralPath "$base\LICENSE.TXT" -Destination "$lic\DotNet.txt"
        Copy-Item -LiteralPath "$base\THIRD-PARTY-NOTICES.TXT" -Destination "$lic\DotNet-Third-Party.txt"
    }
}
Copy-Item -LiteralPath 'Assets','docs' -Destination $dest -Recurse
Copy-Item -LiteralPath 'README.md','LICENSE','NOTICE','THIRD_PARTY_LICENSES.md','ASSET_LICENSES.md','CHANGELOG.md','DEVELOPER.md','ROADMAP.md','SECURITY.md' -Destination $dest
New-Item -ItemType Directory -Path "$dest\tools\Automation" -Force | Out-Null
Copy-Item -LiteralPath 'tools\Automation\README.md','tools\Automation\swisscut.py','tools\Automation\examples.py' -Destination "$dest\tools\Automation"
if (Get-ChildItem $dest -Recurse -File | Where-Object { $_.Extension -in '.pdb','.dll','.bin','.swisscut' -or ($_.Extension -eq '.exe' -and $_.Name -notin 'SwissCut.exe','SwissCut.Cli.exe') }) { throw 'Unexpected binary in package' }
$compiler = @("$env:USERPROFILE\AppData\Local\Programs\Inno Setup 6\ISCC.exe","$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","C:\Program Files (x86)\Inno Setup 6\ISCC.exe") | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
$artifacts = @()
if ($compiler) {
    Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $compiler) 'license.txt') -Destination "$lic\InnoSetup.txt"
    & $compiler /Q tools\SwissCut.iss
    if ($LASTEXITCODE) { throw 'Inno Setup failed' }
    $artifacts += "$out\SwissCut-Setup.exe"
}
$zip = "$out\SwissCut-Portable.zip"
Compress-Archive -LiteralPath $dest -DestinationPath $zip -Force
$artifacts += $zip
$artifacts | ForEach-Object {
    $stream = [IO.File]::OpenRead($_)
    $hash = [Security.Cryptography.SHA256]::Create()
    try { $digest = [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
    finally { $stream.Dispose(); $hash.Dispose() }
    $digest + '  ' + (Split-Path -Leaf $_)
} | Set-Content -Encoding ascii -LiteralPath "$out\SHA256SUMS.txt"
Get-Content -LiteralPath "$out\SHA256SUMS.txt"
