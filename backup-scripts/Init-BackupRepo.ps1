<#
.SYNOPSIS
  Initializes a new Git repository in the backup folder and optionally pushes to a remote.

.PARAMETER BackupPath
  Folder that already contains the copied Services tree (no nested .git).

.PARAMETER RemoteUrl
  Optional. e.g. https://github.com/org/services-backup.git or git@github.com:org/services-backup.git

.PARAMETER Branch
  Branch name (default: main).

.PARAMETER CommitMessage
  Initial commit message.

.PARAMETER Push
  If set, runs git push after commit (requires RemoteUrl).

.EXAMPLE
  .\Init-BackupRepo.ps1 -BackupPath "D:\Curio\Services-backup" -RemoteUrl "https://github.com/you/services-backup.git" -Push
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $BackupPath,

    [string] $RemoteUrl,

    [string] $Branch = 'main',

    [string] $CommitMessage = 'Initial backup: Services monorepo snapshot (no nested .git)',

    [switch] $Push
)

$ErrorActionPreference = 'Stop'

$BackupPath = (Resolve-Path -LiteralPath $BackupPath).Path

# Safety: refuse if any nested .git remains (would cause submodule/nested repo issues)
$nestedGit = Get-ChildItem -LiteralPath $BackupPath -Directory -Filter '.git' -Recurse -Force -ErrorAction SilentlyContinue
if ($nestedGit) {
    $paths = ($nestedGit | ForEach-Object { $_.FullName }) -join "`n  "
    throw "Backup still contains .git folders. Re-run copy with exclusions:`n  $paths"
}

Push-Location $BackupPath
try {
    if (-not (Test-Path -LiteralPath '.git')) {
        git init
    } else {
        Write-Host "Git repo already exists in $BackupPath" -ForegroundColor Yellow
    }

    # Monorepo-friendly ignores (adjust as needed)
    $gitignore = @'
# Build / IDE
bin/
obj/
.vs/
*.user
*.suo

# OS
Thumbs.db
Desktop.ini

# Secrets (never commit)
.env
*.pfx
appsettings.*.local.json
'@
    if (-not (Test-Path -LiteralPath '.gitignore')) {
        Set-Content -LiteralPath '.gitignore' -Value $gitignore -Encoding utf8NoBOM
    }

    git add -A
    $status = git status --porcelain
    if (-not $status) {
        Write-Host "Nothing to commit (working tree clean)." -ForegroundColor Yellow
    } else {
        git commit -m $CommitMessage
    }

    git branch -M $Branch

    if ($RemoteUrl) {
        $remotes = git remote 2>$null
        if ($remotes -notcontains 'origin') {
            git remote add origin $RemoteUrl
        } else {
            git remote set-url origin $RemoteUrl
        }
        Write-Host "Remote 'origin' -> $RemoteUrl" -ForegroundColor Cyan

        if ($Push) {
            git push -u origin $Branch
            Write-Host "Pushed to origin/$Branch" -ForegroundColor Green
        } else {
            Write-Host "Remote configured. Push manually: git push -u origin $Branch" -ForegroundColor Cyan
        }
    } elseif ($Push) {
        throw "Push requested but -RemoteUrl was not provided."
    }
} finally {
    Pop-Location
}
