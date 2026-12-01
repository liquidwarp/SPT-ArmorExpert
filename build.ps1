param(
    [string]$SPTPath = 'D:\SPT\5.0 BE 48982-2ed6fc3-20261129',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$InstallMod,

    [switch]$PackageRelease
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath "$SPTPath\BepInEx\interop\Assembly-CSharp.dll")) {
    throw "SPT 5.0 client interop assemblies not found at '$SPTPath'"
}

$buildArgs = @(
    "$PSScriptRoot\ArmorExpert.slnx"
    "-c", $Configuration
    "-p:SPTPath=$SPTPath"
    "-p:InstallMod=$($InstallMod.IsPresent)"
    "-p:PackageRelease=$($PackageRelease.IsPresent)"
    "-tlp:verbosity=detailed"
)
dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
