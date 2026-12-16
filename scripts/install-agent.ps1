<#
.SYNOPSIS
  Instalează agentul pe calculatorul unui angajat (rulați ca Administrator, din folderul cu Agent.exe).
  Copiază agentul în C:\Program Files\Monitorizare, scrie agent.json și îl pornește automat la logare.

.EXAMPLE
  .\install-agent.ps1 -ServerUrl http://192.168.1.10:5080 -Token <tokenul din panou>
#>
param(
    [Parameter(Mandatory)][string]$ServerUrl,
    [Parameter(Mandatory)][string]$Token
)
$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw "Rulați scriptul ca Administrator." }

& (Join-Path $PSScriptRoot 'check-sac.ps1')

$dest = Join-Path $env:ProgramFiles 'Monitorizare'
New-Item -ItemType Directory -Force $dest | Out-Null
Get-Process Agent -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dest*" } | Stop-Process -Force
Copy-Item (Join-Path $PSScriptRoot 'Agent.exe') $dest -Force

@{ ServerUrl = $ServerUrl; Token = $Token } | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $dest 'agent.json')
# Doar administratorii pot modifica agent.json (angajatul îl poate citi, nu schimba).
icacls (Join-Path $dest 'agent.json') /inheritance:r /grant:r "Administrators:F" "SYSTEM:F" "Users:R" | Out-Null

$startup = [Environment]::GetFolderPath('CommonStartup')
$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut((Join-Path $startup 'Monitorizare.lnk'))
$lnk.TargetPath = Join-Path $dest 'Agent.exe'
$lnk.WorkingDirectory = $dest
$lnk.Description = 'Agent de monitorizare a activității'
$lnk.Save()

Write-Host "Agent instalat în $dest. Pornește automat la logare." -ForegroundColor Green
Write-Host "Nu uitați: în panou, marcați angajatul ca 'Informat' doar după ce a semnat informarea."
