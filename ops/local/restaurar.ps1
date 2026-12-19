# Restores a folder made by respaldar.ps1.
# Without -Aplicar it only tests the backup in a temporary database; the real data is not touched.
param(
    [Parameter(Mandatory)][string]$Respaldo,
    [switch]$Aplicar
)
. "$PSScriptRoot\comun.ps1"
Assert-Ready -Installed

$dump = Join-Path $Respaldo 'base.dump'
$receipts = Join-Path $Respaldo 'comprobantes.tar.gz'
if (-not (Test-Path $dump) -or -not (Test-Path $receipts)) { throw "Esa carpeta no es un respaldo completo: $Respaldo" }

function Invoke-Sql([string]$Database, [string]$Sql) {
    Invoke-Compose exec -T db psql -U leavenops -d $Database -v ON_ERROR_STOP=1 -tA -c $Sql
}

if ($Aplicar) {
    Write-Host 'Esto REEMPLAZA los datos de hoy con los del respaldo.' -ForegroundColor Yellow
    if ((Read-Host 'Escribe RESTAURAR para seguir') -cne 'RESTAURAR') { Write-Host 'Cancelado. No cambió nada.'; return }
    Write-Host 'Primero respaldo lo que hay ahora...'
    & "$PSScriptRoot\respaldar.ps1"
}

# Always restored next to the real database first, so a bad backup cannot damage it.
Invoke-Compose cp $dump db:/tmp/restore.dump
Invoke-Compose cp $receipts api:/tmp/restore.tar.gz
Invoke-Compose exec -T api tar tzf /tmp/restore.tar.gz | Out-Null
Invoke-Sql postgres 'DROP DATABASE IF EXISTS leavenops_restore'
Invoke-Sql postgres 'CREATE DATABASE leavenops_restore'
Invoke-Compose exec -T db pg_restore -U leavenops -d leavenops_restore --no-owner --exit-on-error /tmp/restore.dump
Invoke-Compose exec -T db rm /tmp/restore.dump
Write-Host "Usuarios: $(Invoke-Sql leavenops_restore 'SELECT count(*) FROM users') · Ventas: $(Invoke-Sql leavenops_restore 'SELECT count(*) FROM sales') · Compras: $(Invoke-Sql leavenops_restore 'SELECT count(*) FROM purchases')"

if (-not $Aplicar) {
    Invoke-Sql postgres 'DROP DATABASE leavenops_restore'
    Invoke-Compose exec -T --user root api rm /tmp/restore.tar.gz
    Write-Host 'El respaldo sirve. Tus datos de hoy no se tocaron.' -ForegroundColor Green
    return
}

Invoke-Compose stop api
Invoke-Sql postgres 'DROP DATABASE leavenops WITH (FORCE)'
Invoke-Sql postgres 'ALTER DATABASE leavenops_restore RENAME TO leavenops'
Invoke-Compose start api
Wait-System
Invoke-Compose exec -T --user root api sh -c 'find /data/attachments -mindepth 1 -delete && tar xzf /tmp/restore.tar.gz -C /data/attachments && chown -R $APP_UID /data/attachments && rm /tmp/restore.tar.gz'
Write-Host "Listo. Se restauró el respaldo. Abre http://localhost:$(Get-Port)" -ForegroundColor Green
