<#
.SYNOPSIS
  Full pipeline: copy Services (no .git) → init backup repo → commit → optional push.

.PARAMETER Source
  Services root (default: parent of backup-scripts).

.PARAMETER Destination
  Backup folder path.

.PARAMETER RemoteUrl
  New empty remote repository URL.

.PARAMETER Push
  Push to origin after initial commit.

.EXAMPLE
  .\Backup-Services.ps1 `
    -Destination "D:\Curio\Services-backup" `
    -RemoteUrl "https://github.com/your-org/services-backup.git" `
    -Push
#>
[CmdletBinding()]
param(
    [string] $Source = (Split-Path -Parent $PSScriptRoot),

    [Parameter(Mandatory = $true)]
    [string] $Destination,

    [string] $RemoteUrl,

    [string] $Branch = 'main',

    [switch] $Push,

    [switch] $SkipCopy
)

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot

if (-not $SkipCopy) {
    & "$scriptDir\Copy-ServicesWithoutGit.ps1" -Source $Source -Destination $Destination
}

$initParams = @{
    BackupPath    = $Destination
    Branch        = $Branch
}
if ($RemoteUrl) { $initParams['RemoteUrl'] = $RemoteUrl }
if ($Push) { $initParams['Push'] = $true }

& "$scriptDir\Init-BackupRepo.ps1" @initParams

Write-Host ""
Write-Host "Backup pipeline finished." -ForegroundColor Green
Write-Host "  Source (unchanged): $Source"
Write-Host "  Backup repo:        $Destination"
