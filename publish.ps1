# Run from a Windows x64 developer environment with .NET 8 SDK.
[CmdletBinding()]
param(
    [ValidateSet('lite', 'full', 'both')]
    [string]$Edition = 'both',
    [switch]$Store,
    [string]$MakeAppx
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\PureUninstall.App'
$csproj = Join-Path $project 'PureUninstall.App.csproj'
$version = ([xml](Get-Content -Raw -LiteralPath $csproj)).Project.PropertyGroup.Version
$dist = Join-Path $PSScriptRoot 'dist'
$stage = Join-Path $dist ([Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $stage
$prefix = Join-Path $dist "PureUninstall-$version"

foreach ($kind in 'lite', 'full') {
    if ($Edition -notin 'both', $kind -and !($Store -and $kind -eq 'full')) { continue }
    $out = Join-Path $stage $kind
    $selfContained = ($kind -eq 'full').ToString().ToLowerInvariant()
    $options = @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=None')
    if ($kind -eq 'full') { $options += '-p:EnableCompressionInSingleFile=true' }

    dotnet publish $csproj -c Release -r win-x64 --self-contained $selfContained @options -o $out
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $kind" }
    $exe = Join-Path $out 'PureUninstall.exe'
    if (!(Test-Path -LiteralPath $exe) -or @(Get-ChildItem -LiteralPath $out).Count -ne 1) {
        throw "Expected a single executable in $out"
    }
    $zip = "$prefix-portable-$kind.zip"
    Compress-Archive -LiteralPath $exe -DestinationPath $zip -CompressionLevel Optimal -Force
    Get-Item -LiteralPath $exe, $zip | Select-Object Name, Length
}

if ($Store) {
    if (!$MakeAppx) {
        $kits = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10'
        $MakeAppx = Get-ChildItem "$kits\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
        if (!$MakeAppx) { $MakeAppx = Join-Path $kits 'App Certification Kit\makeappx.exe' }
    }
    if (!(Test-Path -LiteralPath $MakeAppx)) { throw 'Install MakeAppx or specify -MakeAppx.' }
    $layout = Join-Path $stage 'full'
    $assets = Join-Path $layout 'Assets'
    $null = New-Item -ItemType Directory -Path $assets
    Copy-Item -Path "$project\Assets\*.png" -Destination $assets
    Copy-Item -LiteralPath "$project\store\Package.appxmanifest" -Destination "$layout\AppxManifest.xml"
    & $MakeAppx pack /d $layout /p "$prefix-x64-store-unsigned.msix" /o
    if ($LASTEXITCODE -ne 0) { throw 'MakeAppx failed' }
}
