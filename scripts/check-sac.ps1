<#
.SYNOPSIS
  Verifică starea Smart App Control. Dacă e pornit, agentul trebuie să fie semnat digital ca să ruleze.
#>
$state = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
$signed = $false
$exe = Join-Path $PSScriptRoot 'Agent.exe'
if (Test-Path $exe) { $signed = (Get-AuthenticodeSignature $exe).Status -eq 'Valid' }

switch ($state) {
    1 {
        if ($signed) { Write-Host "Smart App Control: PORNIT. Agentul este semnat — OK." -ForegroundColor Green }
        else { Write-Warning "Smart App Control: PORNIT, iar agentul NU este semnat. Windows îl va bloca. Vezi INSTALARE.md, 'Semnarea agentului'." }
    }
    2 { Write-Warning "Smart App Control: în EVALUARE. Poate bloca agentul nesemnat; se recomandă semnarea." }
    default { Write-Host "Smart App Control: oprit — agentul poate rula și nesemnat." -ForegroundColor Green }
}
