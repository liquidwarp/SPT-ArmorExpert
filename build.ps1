param(
    [string]$SPTPath,

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [switch]$InstallMod,

    [switch]$PackageRelease,

    [switch]$Test
)

$ErrorActionPreference = 'Stop'

if (-not $PSBoundParameters.ContainsKey('SPTPath')) {
    $SPTPath = dotnet msbuild "$PSScriptRoot\Directory.Build.props" -getProperty:SPTPath
    if ($LASTEXITCODE -ne 0) { throw "Could not read SPTPath from MSBuild. $SPTPath" }
}
if (-not $SPTPath) { throw 'Pass -SPTPath or define SPTPath in SPT.5.0.local.props above the repository.' }

if (-not (Test-Path -LiteralPath "$SPTPath\BepInEx\interop\Assembly-CSharp.dll")) {
    throw "SPT 5.0 client interop assemblies not found at '$SPTPath'"
}

$SPTPath = (Resolve-Path -LiteralPath $SPTPath).Path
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

if ($Test) {
    dotnet test "$PSScriptRoot\Tests\ArmorExpert.Tests.csproj" -c $Configuration "-p:SPTPath=$SPTPath" "-p:BuildProjectReferences=false" "-p:NuGetAudit=false" -tl:off --logger "console;verbosity=normal"
    if ($LASTEXITCODE -ne 0) { throw "NUnit tests failed ($LASTEXITCODE)" }
}
