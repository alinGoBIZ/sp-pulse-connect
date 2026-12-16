<#
.SYNOPSIS
  Publică serverul pentru Ubuntu Server (linux-x64, self-contained) în publish\Server-linux,
  împreună cu fișierele de deployment (systemd, Caddy, appsettings de producție).
  Rulați pe calculatorul de dezvoltare (Windows); copiați apoi folderul pe VPS.

.EXAMPLE
  .\scripts\publish-server-linux.ps1
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\publish\Server-linux')
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$Output = [IO.Path]::GetFullPath($Output)

Write-Host "Publicare server (linux-x64, self-contained)..." -ForegroundColor Cyan
dotnet publish "$root\src\Server" -c Release -r linux-x64 --self-contained true -o $Output --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publicarea serverului a eșuat." }
Remove-Item "$Output\appsettings.Development.json" -ErrorAction SilentlyContinue

# Fișiere de deployment alături de binar (inclusiv instalatorul unic pentru VPS).
Copy-Item "$root\deploy\sp-pulse-connect.service", "$root\deploy\Caddyfile", "$root\deploy\install-on-vps.sh" $Output -Force
Copy-Item "$root\deploy\appsettings.Production.sample.json" (Join-Path $Output 'appsettings.Production.json') -Force

Write-Host "Gata: $Output" -ForegroundColor Green
Write-Host "Pași pe VPS: vezi docs\INSTALARE.md, secțiunea 'Serverul pe Ubuntu Server'." -ForegroundColor Yellow
