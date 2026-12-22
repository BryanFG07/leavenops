# Backup: database + receipts, in one folder per run. Old backups made by this script are pruned.
# With the 'windows' option it uses PostgreSQL's own tools, so it works even when Docker Desktop is closed or broken.
# With the 'docker' option the database is in a container, so Docker Desktop must be running.
param(
    [string]$Carpeta = $(if ($env:LEAVENOPS_LOCAL_BACKUPS) { $env:LEAVENOPS_LOCAL_BACKUPS } else { Join-Path $HOME 'LeavenOps-Respaldos' }),
    # Optional second copy: a OneDrive or Google Drive folder, or a USB drive.
    [string]$CopiarA = '',
    [ValidateRange(1, 3650)][int]$Dias = 14
)
. "$PSScriptRoot\comun.ps1"
Assert-Installed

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
$dump = Join-Path $partial 'base.dump'

if ((Get-Mode) -eq 'windows') {
    Use-AppPassword
    try {
        Invoke-Pg pg_dump @('-h', 'localhost', '-p', (Get-Setting 'DB_PORT'), '-U', (Get-Setting 'DB_NAME'), '-d', (Get-Setting 'DB_NAME'), '-Fc', '-f', $dump)
    }
    finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }
    # Proves the file can be read back before it counts as a backup.
    Invoke-Pg pg_restore @('--list', $dump) | Out-Null
    & $Tar -czf (Join-Path $partial 'comprobantes.tar.gz') -C (Get-Setting 'ATTACHMENTS_DIR') .
    if ($LASTEXITCODE -ne 0) { throw 'No se pudieron copiar los comprobantes. El respaldo no se terminó.' }
}
else {
    Assert-Docker
    # Starts the system if it was stopped (does nothing when it is running): the copies are made inside it.
    Invoke-Compose up -d --wait db api
    # Written inside the containers and copied out: PowerShell 5.1 corrupts binary output in pipes.
    Invoke-Compose exec -T db pg_dump -U leavenops -d leavenops -Fc -f /tmp/backup.dump
    Invoke-Compose exec -T db pg_restore --list /tmp/backup.dump | Out-Null
    Invoke-Compose cp db:/tmp/backup.dump $dump
    Invoke-Compose exec -T db rm /tmp/backup.dump
    Invoke-Compose exec -T api tar czf /tmp/receipts.tar.gz -C /data/attachments .
    Invoke-Compose cp api:/tmp/receipts.tar.gz (Join-Path $partial 'comprobantes.tar.gz')
    Invoke-Compose exec -T api rm /tmp/receipts.tar.gz
}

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
