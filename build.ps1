param(
    [string]$VintageStoryPath = $env:VINTAGE_STORY,
    [string]$ManifoldDll,
    [switch]$RunTests
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!$VintageStoryPath) { $VintageStoryPath = Join-Path $env:APPDATA 'Vintagestory' }
if (!(Test-Path (Join-Path $VintageStoryPath 'VintagestoryAPI.dll'))) { throw 'Vintage Story install not found' }
if (!$ManifoldDll -or !(Test-Path $ManifoldDll)) { throw 'Supply the extracted Manifold DLL with -ManifoldDll' }
if ($RunTests) {
    dotnet test tests/RetroTale.Core.Tests/RetroTale.Core.Tests.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed' }
}
dotnet build RetroTale.csproj -c Release "-p:VintageStoryPath=$VintageStoryPath" "-p:ManifoldDll=$ManifoldDll"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
# Prevent accidental publication of the incomplete scaffold.
throw 'Packaging disabled until game-facing implementation and integration tests are complete. Intended name: RetroTale_m<version>_VS1.22.7.zip'
