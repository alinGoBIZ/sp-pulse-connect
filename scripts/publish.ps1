<#
.SYNOPSIS
  Construiește versiunile de instalare: publish\Server (serverul + panoul) și publish\Agent (Agent.exe, un singur fișier).

.PARAMETER CertThumbprint
  Opțional: amprenta unui certificat de semnare a codului din magazinul Windows (CurrentUser\My).
  Dacă e dată, Agent.exe și Server.exe sunt semnate cu signtool (necesită Windows SDK).
  Fără semnătură, Smart App Control blochează agentul pe calculatoarele unde e pornit.

.EXAMPLE
  .\scripts\publish.ps1
  .\scripts\publish.ps1 -CertThumbprint 0123ABCD...
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\publish'),
    [string]$CertThumbprint,
    [string]$Version = '1.1.0',
    [string]$SignKey = (Join-Path $PSScriptRoot '..\keys\agent-signing.key')
)
$ErrorActionPreference = 'Stop'
if ([version]$Version -lt [version]'1.1.0') { throw 'Versiunea agentului trebuie să fie cel puțin 1.1.0.' }
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$Output = [IO.Path]::GetFullPath($Output)

Write-Host "Publicare server..." -ForegroundColor Cyan
dotnet publish "$root\src\Server" -c Release -r win-x64 --self-contained true -o "$Output\Server" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publicarea serverului a eșuat." }
Remove-Item "$Output\Server\appsettings.Development.json" -ErrorAction SilentlyContinue

Write-Host "Publicare agent (versiune $Version)..." -ForegroundColor Cyan
dotnet publish "$root\src\Agent" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none `
    -p:Version=$Version -p:InformationalVersion=$Version -o "$Output\Agent" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publicarea agentului a eșuat." }

Write-Host "Publicare Updater..." -ForegroundColor Cyan
dotnet publish "$root\src\Updater" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$Output\Agent" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Publicarea Updater-ului a eșuat." }

Copy-Item "$root\src\Agent\agent.example.json" "$Output\Agent\agent.json" -Force
Copy-Item "$root\scripts\install-agent.ps1", "$root\scripts\check-sac.ps1" "$Output\Agent\" -Force

# Pachetul de actualizare: doar executabilele (agent.json și coada din %LOCALAPPDATA% rămân la update).
Write-Host "Împachetare pachet de actualizare semnat..." -ForegroundColor Cyan
$pkgDir = Join-Path $env:TEMP "monitorizare-build\pkg-$Version"
if (Test-Path $pkgDir) { Remove-Item $pkgDir -Recurse -Force }
New-Item -ItemType Directory -Force $pkgDir | Out-Null
Copy-Item "$Output\Agent\Agent.exe", "$Output\Agent\Updater.exe" $pkgDir -Force

$zip = Join-Path $Output "agent-$Version.zip"
$manifest = Join-Path $Output "agent-$Version.manifest.json"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $pkgDir '*') -DestinationPath $zip

if (-not (Test-Path $SignKey)) { throw "Nu găsesc cheia privată de semnare: $SignKey. Generați-o cu 'dotnet run --project src/SignTool -- genkey keys'." }
dotnet run --project "$root\src\SignTool" -c Release -- sign $zip $SignKey $Version $manifest
if ($LASTEXITCODE -ne 0) { throw "Semnarea pachetului a eșuat." }
Write-Host "Pachet: $zip + manifest: $manifest" -ForegroundColor Green

if ($CertThumbprint) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $signtool) { throw "Nu găsesc signtool.exe. Instalați Windows SDK (winget install Microsoft.WindowsSDK.10.0.26100)." }
    foreach ($exe in "$Output\Agent\Agent.exe", "$Output\Server\Server.exe") {
        & $signtool.FullName sign /sha1 $CertThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $exe
        if ($LASTEXITCODE -ne 0) { throw "Semnarea a eșuat pentru $exe" }
    }
    Write-Host "Executabile semnate." -ForegroundColor Green
} else {
    Write-Warning "Executabilele NU sunt semnate. Vezi docs\INSTALARE.md, secțiunea 'Semnarea agentului'."
}

Write-Host "Gata: $Output" -ForegroundColor Green

