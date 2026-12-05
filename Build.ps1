param(
    [Parameter(Mandatory)][string] $GameDirectory,
    [string] $DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$game = (Get-Item -LiteralPath $GameDirectory).FullName
if (-not (Test-Path -LiteralPath (Join-Path $game 'mods\STS2-RitsuLib\RitsuLib.References.props'))) {
    throw 'Install the matching RitsuLib runtime in the game before building.'
}
$build = Join-Path $PSScriptRoot 'artifacts\SpireWatch.Mod'
Push-Location -LiteralPath $PSScriptRoot
try {
    & $DotNet build .\src\SpireWatch.Mod -c Release "-p:GameDirectory=$game" -o $build
    if ($LASTEXITCODE -ne 0) { throw 'Mod compilation failed.' }
    Copy-Item -LiteralPath .\src\SpireWatch.Mod\mod_manifest.json -Destination $build
    & $DotNet publish .\src\SpireWatch.Viewer -c Release -r win-x64 --self-contained true -o (Join-Path $build 'viewer')
    if ($LASTEXITCODE -ne 0) { throw 'Viewer publication failed.' }
}
finally {
    Pop-Location
}
