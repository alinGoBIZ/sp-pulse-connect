<#
.SYNOPSIS
  Înscrie și instalează agentul pe un PC nou, per-utilizator (fără drepturi de administrator).
  Folosește codul secret de înscriere din panou (Setări → Înscrierea PC-urilor noi).
  Nu are nevoie de Agent.exe local: îl descarcă de la server (ultima versiune publicată).

.EXAMPLE
  .\install-agent.ps1 -Server https://pulse.exemplu.ro -Secret <codul din panou>
#>
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Secret
)
$ErrorActionPreference = 'Stop'
$Server = $Server.TrimEnd('/')
if (([Uri]$Server).Scheme -ne 'https') { throw 'Este necesar HTTPS pentru instalare.' }
$auth = $null

# 1. Înscriere: codul merge în corpul POST (niciodată în URL) → token Bearer.
$body = @{ Secret = $Secret; MachineName = $env:COMPUTERNAME } | ConvertTo-Json
try {
    $enroll = Invoke-RestMethod -Uri "$Server/api/agent/enroll" -Method Post -ContentType 'application/json' -Body $body
} catch {
    throw "Înscriere eșuată (cod greșit sau înscrierea e dezactivată în panou): $($_.Exception.Message)"
}
$token = $enroll.token
if (-not $token) { throw "Înscriere eșuată: serverul nu a întors un token." }
$auth = @{ Authorization = "Bearer $token" }

# 2. Află versiunea „latest" și descarcă pachetul (cu Bearer).
$manifest = Invoke-RestMethod -Uri "$Server/api/agent/update/manifest" -Headers $auth
if (-not $manifest.version) { throw "Serverul nu are nicio versiune de agent publicată. Publicați una în panou (Actualizări)." }

$dest = Join-Path $env:LOCALAPPDATA 'SPPulseConnect\app'
New-Item -ItemType Directory -Force $dest | Out-Null
$tmpZip = Join-Path $env:TEMP "agent-$($manifest.version).zip"
Invoke-WebRequest -Uri "$Server/api/agent/update/package?version=$($manifest.version)" -Headers $auth -OutFile $tmpZip

# 3. Oprește un agent existent din acest folder și extrage noua versiune.
Get-Process Agent -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dest*" } | Stop-Process -Force
Expand-Archive -Path $tmpZip -DestinationPath $dest -Force
Remove-Item $tmpZip -Force

# 4. Scrie agent.json (ServerUrl + Token) lângă executabil.
@{ ServerUrl = $Server; Token = $token } | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $dest 'agent.json')

# 5. Pornire automată la logare — per-utilizator, fără elevare (HKCU\...\Run).
$exe = Join-Path $dest 'Agent.exe'
New-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' `
    -Name 'SP Pulse Connect' -Value "`"$exe`"" -PropertyType String -Force | Out-Null

# 6. Pornește agentul acum.
Start-Process $exe -WorkingDirectory $dest

Write-Host "Agent înscris și pornit pentru $env:USERNAME (versiune $($manifest.version))." -ForegroundColor Green
Write-Host "În panou apare ca NEINFORMAT — marcați-l 'Informat' doar după ce angajatul a semnat informarea." -ForegroundColor Yellow

