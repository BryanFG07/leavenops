# Backup: database + receipts, in one folder per run. Old backups made by this script are pruned.
param(
    [string]$Carpeta = $(if ($env:LEAVENOPS_LOCAL_BACKUPS) { $env:LEAVENOPS_LOCAL_BACKUPS } else { Join-Path $HOME 'LeavenOps-Respaldos' }),
    # Optional second copy: a OneDrive or Google Drive folder, or a USB drive.
    [string]$CopiarA = '',
    [ValidateRange(1, 3650)][int]$Dias = 14
)
. "$PSScriptRoot\comun.ps1"
Assert-Ready -Installed

$pattern = '^\d{4}-\d{2}-\d{2}_\d{6}$'
function Remove-OldBackups([string]$Folder) {
    # The 3 newest always stay, even if the computer was off for weeks.
    Get-ChildItem $Folder -Directory | Where-Object { $_.Name -match $pattern } | Sort-Object Name -Descending |
        Select-Object -Skip 3 |
        Where-Object { [datetime]::ParseExact($_.Name, 'yyyy-MM-dd_HHmmss', [Globalization.CultureInfo]::InvariantCulture) -lt (Get-Date).AddDays(-$Dias) } |
        Remove-Item -Recurse -Force
}

$stamp = Get-Date -Format 'yyyy-MM-dd_HHmmss'
$target = Join-Path $Carpeta $stamp
$partial = "$target.incompleto"
New-Item -ItemType Directory -Force $partial | Out-Null

# Written inside the containers and copied out: PowerShell 5.1 corrupts binary output in pipes.
Invoke-Compose exec -T db pg_dump -U leavenops -d leavenops -Fc -f /tmp/backup.dump
Invoke-Compose exec -T db pg_restore --list /tmp/backup.dump | Out-Null
Invoke-Compose cp db:/tmp/backup.dump (Join-Path $partial 'base.dump')
Invoke-Compose exec -T db rm /tmp/backup.dump
Invoke-Compose exec -T api tar czf /tmp/receipts.tar.gz -C /data/attachments .
Invoke-Compose cp api:/tmp/receipts.tar.gz (Join-Path $partial 'comprobantes.tar.gz')
Invoke-Compose exec -T api rm /tmp/receipts.tar.gz

# The final name only exists once the backup is complete.
Rename-Item $partial $stamp
Remove-OldBackups $Carpeta
Write-Host "Respaldo listo: $target" -ForegroundColor Green

if ($CopiarA) {
    if (-not (Test-Path $CopiarA)) { throw "El respaldo se hizo, pero no existe la carpeta para la copia: $CopiarA" }
    Copy-Item $target $CopiarA -Recurse
    Remove-OldBackups $CopiarA
    Write-Host "Copia lista en: $CopiarA" -ForegroundColor Green
}
