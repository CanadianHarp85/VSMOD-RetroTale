param(
    [string]$VintageStoryPath = $env:VINTAGE_STORY,
    [string]$ManifoldDll,
    [switch]$RunTests
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$VintageStoryPath) { $VintageStoryPath = Join-Path $env:APPDATA 'Vintagestory' }
    $VintageStoryPath = (Resolve-Path $VintageStoryPath).Path
    foreach ($lib in 'VintagestoryAPI.dll','Mods/VSEssentials.dll','Mods/VSSurvivalMod.dll') {
        if (!(Test-Path (Join-Path $VintageStoryPath $lib))) { throw "Missing Vintage Story assembly $lib" }
    }
    $buildArgs = @('build','RetroTale.csproj','-c','Release',"-p:VintageStoryPath=$VintageStoryPath")
    if ($ManifoldDll) {
        $ManifoldDll = (Resolve-Path $ManifoldDll).Path
        $buildArgs += "-p:ManifoldDll=$ManifoldDll"
    }
    if ($RunTests) {
        dotnet test tests/RetroTale.Core.Tests/RetroTale.Core.Tests.csproj -c Release
        if ($LASTEXITCODE) { throw 'Core tests failed' }
    }
    dotnet @buildArgs
    if ($LASTEXITCODE) { throw 'Build failed' }

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $version = (Get-Content modinfo.json -Raw | ConvertFrom-Json).version
    $releases = [IO.Directory]::CreateDirectory((Join-Path $PWD 'releases')).FullName
    $path = Join-Path $releases "RetroTale_m${version}_VS1.22.7.zip"
    $tmp = "$path.tmp"
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
    $zip = [IO.Compression.ZipFile]::Open($tmp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in 'modinfo.json','LICENSE','RetroTale.dll') {
            $src = if ($name -eq 'RetroTale.dll') { "bin/Release/net10.0/$name" } else { $name }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Resolve-Path $src).Path, $name)
        }
        Get-ChildItem assets -Recurse -File | ForEach-Object {
            $entry = $_.FullName.Substring($PWD.Path.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $entry)
        }
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath $tmp -Destination $path -Force
    Write-Output $path
} finally { Pop-Location }
