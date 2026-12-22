# Restores a folder made by respaldar.ps1. Backups of both options ('windows' and 'docker') work in either one.
# Without -Aplicar it only tests the backup in a temporary database; the real data is not touched.
param(
    [Parameter(Mandatory)][string]$Respaldo,
    [switch]$Aplicar
)
. "$PSScriptRoot\comun.ps1"
Assert-Installed

$dump = Join-Path $Respaldo 'base.dump'
$receipts = Join-Path $Respaldo 'comprobantes.tar.gz'
if (-not (Test-Path $dump) -or -not (Test-Path $receipts)) { throw "Esa carpeta no es un respaldo completo: $Respaldo" }
& $Tar -tzf $receipts | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'El archivo de comprobantes del respaldo está dañado.' }
$windows = (Get-Mode) -eq 'windows'
# The 'docker' option needs its containers for everything; 'windows' only to stop the system while swapping.
if (-not $windows -or $Aplicar) { Assert-Docker }

if ($Aplicar) {
    Write-Host 'Esto REEMPLAZA los datos de hoy con los del respaldo.' -ForegroundColor Yellow
    if ((Read-Host 'Escribe RESTAURAR para seguir') -cne 'RESTAURAR') { Write-Host 'Cancelado. No cambió nada.'; return }
    Write-Host 'Primero respaldo lo que hay ahora...'
    & "$PSScriptRoot\respaldar.ps1"
}

function Show-Counts([scriptblock]$Sql) {
    Write-Host "Usuarios: $(& $Sql 'SELECT count(*) FROM users') · Ventas: $(& $Sql 'SELECT count(*) FROM sales') · Compras: $(& $Sql 'SELECT count(*) FROM purchases')"
}

if ($windows) {
    $db = Get-Setting 'DB_NAME'
    $scratch = "${db}_restore"
    Use-AppPassword
    try {
        # Always restored next to the real database first, so a bad backup cannot damage it.
        Invoke-AppSql postgres "DROP DATABASE IF EXISTS $scratch" | Out-Null
        Invoke-AppSql postgres "CREATE DATABASE $scratch" | Out-Null
        Invoke-Pg pg_restore @('-h', 'localhost', '-p', (Get-Setting 'DB_PORT'), '-U', $db, '-d', $scratch, '--no-owner', '--no-acl', '--exit-on-error', $dump)
        Show-Counts { param($q) Invoke-AppSql $scratch $q }

        if (-not $Aplicar) {
            Invoke-AppSql postgres "DROP DATABASE $scratch" | Out-Null
            Write-Host 'El respaldo sirve. Tus datos de hoy no se tocaron.' -ForegroundColor Green
            return
        }

        Invoke-Compose stop api
        Invoke-AppSql postgres "DROP DATABASE $db WITH (FORCE)" | Out-Null
        Invoke-AppSql postgres "ALTER DATABASE $scratch RENAME TO $db" | Out-Null
        Invoke-AppSql postgres "REVOKE ALL ON DATABASE $db FROM PUBLIC" | Out-Null
    }
    finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

    $attachments = Get-Setting 'ATTACHMENTS_DIR'
    Get-ChildItem $attachments -Force | Remove-Item -Recurse -Force
    & $Tar -xzf $receipts -C $attachments
    if ($LASTEXITCODE -ne 0) { throw 'La base se restauró, pero no los comprobantes. Pide ayuda antes de usar el sistema.' }
    Invoke-Compose start api
}
else {
    function Invoke-Sql([string]$Database, [string]$Sql) {
        # One statement per call: DROP and CREATE DATABASE cannot run inside a transaction.
        Invoke-Compose exec -T -e 'PGOPTIONS=-c client_min_messages=warning' db psql -U leavenops -d $Database -v ON_ERROR_STOP=1 -q -tA -c $Sql
    }
    # Always restored next to the real database first, so a bad backup cannot damage it.
    Invoke-Compose cp $dump db:/tmp/restore.dump
    Invoke-Compose cp $receipts api:/tmp/restore.tar.gz
    Invoke-Sql postgres 'DROP DATABASE IF EXISTS leavenops_restore' | Out-Null
    Invoke-Sql postgres 'CREATE DATABASE leavenops_restore' | Out-Null
    Invoke-Compose exec -T db pg_restore -U leavenops -d leavenops_restore --no-owner --no-acl --exit-on-error /tmp/restore.dump
    Invoke-Compose exec -T db rm /tmp/restore.dump
    Show-Counts { param($q) Invoke-Sql leavenops_restore $q }

    if (-not $Aplicar) {
        Invoke-Sql postgres 'DROP DATABASE leavenops_restore' | Out-Null
        Invoke-Compose exec -T --user root api rm /tmp/restore.tar.gz
        Write-Host 'El respaldo sirve. Tus datos de hoy no se tocaron.' -ForegroundColor Green
        return
    }

    Invoke-Compose stop api
    Invoke-Sql postgres 'DROP DATABASE leavenops WITH (FORCE)' | Out-Null
    Invoke-Sql postgres 'ALTER DATABASE leavenops_restore RENAME TO leavenops' | Out-Null
    Invoke-Compose start api
    Wait-System
    Invoke-Compose exec -T --user root api sh -c 'find /data/attachments -mindepth 1 -delete && tar xzf /tmp/restore.tar.gz -C /data/attachments && chown -R $APP_UID /data/attachments && rm /tmp/restore.tar.gz'
}
Wait-System
Write-Host "Listo. Se restauró el respaldo. Abre http://localhost:$(Get-Port)" -ForegroundColor Green
