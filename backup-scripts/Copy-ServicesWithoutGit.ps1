<#
.SYNOPSIS
  Copies the Services folder to a backup location, excluding all .git directories.

.DESCRIPTION
  Uses robocopy to mirror source → destination without modifying the source.
  Nested .git folders (per-service repos) are excluded. The source tree is never deleted.

.PARAMETER Source
  Path to the Services folder (e.g. D:\Curio\Services).

.PARAMETER Destination
  Path for the backup copy (e.g. D:\Curio\Services-backup).

.EXAMPLE
  .\Copy-ServicesWithoutGit.ps1 -Source "D:\Curio\Services" -Destination "D:\Curio\Services-backup"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Source,

    [Parameter(Mandatory = $true)]
    [string] $Destination
)

$ErrorActionPreference = 'Stop'

$Source = (Resolve-Path -LiteralPath $Source).Path
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)

if (-not (Test-Path -LiteralPath $Source)) {
    throw "Source does not exist: $Source"
}

# Do not copy the backup-scripts output into itself if destination is under source
$sourceNorm = $Source.TrimEnd('\') + '\'
$destNorm = $Destination.TrimEnd('\') + '\'
if ($destNorm.StartsWith($sourceNorm, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Warning "Destination is inside Source. Ensure robocopy excludes the backup folder if needed."
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null

# /E     = subdirectories including empty
# /XD    = exclude directories named .git (at any level)
# /XF    = optional: exclude this script's lock files if needed
# Exit codes 0-7 = success for robocopy
$robocopyArgs = @(
    $Source,
    $Destination,
    '/E',
    '/XD', '.git',
    '/R:2',
    '/W:3',
    '/NFL', '/NDL', '/NJH', '/NJS'
)

Write-Host "Copying (excluding .git):" -ForegroundColor Cyan
Write-Host "  From: $Source"
Write-Host "  To:   $Destination"

& robocopy @robocopyArgs
$exitCode = $LASTEXITCODE

# Robocopy: 0-7 = copied OK; 8+ = errors
if ($exitCode -ge 8) {
    throw "robocopy failed with exit code $exitCode"
}

Write-Host "Copy completed (robocopy exit $exitCode)." -ForegroundColor Green
Write-Host "Original repositories under $Source were not modified."
