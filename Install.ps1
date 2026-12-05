param(
    [Parameter(Mandatory)][string] $GameDirectory,
    [ValidateSet('Install', 'Uninstall')][string] $Action = 'Install'
)

$ErrorActionPreference = 'Stop'
$game = (Get-Item -LiteralPath $GameDirectory).FullName
if (-not (Test-Path -LiteralPath (Join-Path $game 'SlayTheSpire2.exe') -PathType Leaf)) {
    throw 'Select the Slay the Spire 2 installation directory.'
}
if (Get-Process -Name SlayTheSpire2 -ErrorAction SilentlyContinue) {
    throw 'Close Slay the Spire 2 before changing the installation.'
}
$id = 'SpireWatch.Mod'
$mods = Join-Path $game 'mods'
$destination = Join-Path $mods $id

if ($Action -eq 'Uninstall') {
    $installed = Get-Item -LiteralPath $destination
    $manifest = Get-Content -LiteralPath (Join-Path $destination 'mod_manifest.json') -Raw | ConvertFrom-Json
    if ($manifest.id -ne $id -or ($installed.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'The destination does not contain this Mod.'
    }
    $backup = Join-Path $game "SpireWatch-uninstalled-$([Guid]::NewGuid())"
    Move-Item -LiteralPath $installed.FullName -Destination $backup
    Write-Output "Removed from mods. Backup: $backup"
    return
}

if (Test-Path -LiteralPath $destination) {
    throw 'SpireWatch is already installed. Uninstall the existing copy before upgrading.'
}
$source = Join-Path $PSScriptRoot "artifacts\$id"
foreach ($file in 'mod_manifest.json','SpireWatch.Mod.dll','viewer\SpireWatch.Viewer.exe') {
    if (-not (Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)) {
        throw "Build output is missing $file."
    }
}
$stage = Join-Path $game "SpireWatch-staging-$([Guid]::NewGuid())"
Copy-Item -LiteralPath $source -Recurse -Destination $stage
New-Item -Path $mods -ItemType Directory -Force | Out-Null
Move-Item -LiteralPath $stage -Destination $destination
Write-Output "Installed: $destination"
