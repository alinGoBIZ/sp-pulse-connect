<#
.SYNOPSIS
  Împachetează serverul Linux într-un tar.gz și publică un GitHub Release,
  ca VPS-ul să se instaleze cu o singură comandă (deploy\bootstrap-vps.sh).
  Rulați pe calculatorul de dezvoltare (Windows). Necesită `gh` autentificat (gh auth login)
  și un remote GitHub configurat (sau dați -Repo OWNER/REPO).

.EXAMPLE
  .\scripts\release-server-linux.ps1 -Version v1.0.0
  .\scripts\release-server-linux.ps1 -Version v1.0.0 -Repo firma/sp-pulse-connect
#>
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$Repo,
    [string]$Notes = "Server SP Pulse Connect (linux-x64). Instalare: vezi docs/INSTALARE.md."
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$asset = 'sp-pulse-connect-server-linux-x64.tar.gz'

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw "Nu găsesc 'gh' (GitHub CLI). Instalați-l (winget install GitHub.cli) și rulați 'gh auth login'."
}

# 1. Construiește pachetul Linux (include install-on-vps.sh + șabloanele).
& (Join-Path $PSScriptRoot 'publish-server-linux.ps1')
$serverDir = Join-Path $root 'publish\Server-linux'
if (-not (Test-Path (Join-Path $serverDir 'Server'))) { throw "Lipsește binarul Server din $serverDir." }

# 2. Arhivează conținutul (install-on-vps.sh ajunge la rădăcina arhivei).
$out = Join-Path $root "publish\$asset"
if (Test-Path $out) { Remove-Item $out -Force }
Write-Host "Împachetare $asset..." -ForegroundColor Cyan
tar -czf $out -C $serverDir .
if ($LASTEXITCODE -ne 0) { throw "Arhivarea a eșuat." }

# 3. Creează sau actualizează Release-ul și încarcă asset-ul.
$repoArgs = @(); if ($Repo) { $repoArgs = @('--repo', $Repo) }
Write-Host "Publicare Release $Version..." -ForegroundColor Cyan
gh release view $Version @repoArgs *> $null
if ($LASTEXITCODE -eq 0) {
    gh release upload $Version $out @repoArgs --clobber
} else {
    gh release create $Version $out @repoArgs --title $Version --notes $Notes
}
if ($LASTEXITCODE -ne 0) { throw "Publicarea Release-ului a eșuat." }
Write-Host "Gata: Release $Version cu $asset." -ForegroundColor Green
