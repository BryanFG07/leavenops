# Creates (or replaces) the daily backup in the Windows Task Scheduler, for the current user.
[CmdletBinding(SupportsShouldProcess)]
param([string]$Hora = '21:00', [string]$CopiarA = '')
. "$PSScriptRoot\comun.ps1"
if (-not (Test-Path $Settings)) { throw 'Primero instala el sistema.' }
if ($CopiarA -and -not (Test-Path $CopiarA)) { throw "No existe esa carpeta: $CopiarA" }

$script = Join-Path $InstallDir 'respaldar.ps1'
$arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$script`""
if ($CopiarA) { $arguments += " -CopiarA `"$($CopiarA.TrimEnd('\'))`"" }
$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments
$trigger = New-ScheduledTaskTrigger -Daily -At $Hora
# If the computer was off at that time, the backup runs as soon as it is on again.
$options = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
if ($PSCmdlet.ShouldProcess("Respaldo diario a las $Hora")) {
    Register-ScheduledTask -TaskName 'LeavenOps respaldo diario' -Action $action -Trigger $trigger -Settings $options -Force | Out-Null
    Write-Host "Listo. Respaldo todos los días a las $Hora." -ForegroundColor Green
}
