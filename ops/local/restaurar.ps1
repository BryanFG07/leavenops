# Restores a folder made by respaldar.ps1 (this version or the previous one, with the database in Docker).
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

$db = Get-Setting 'DB_NAME'
$scratch = "${db}_restore"

if ($Aplicar) {
    # The system has to be stopped while its database is swapped.
    Assert-Docker
    Write-Host 'Esto REEMPLAZA los datos de hoy con los del respaldo.' -ForegroundColor Yellow
    if ((Read-Host 'Escribe RESTAURAR para seguir') -cne 'RESTAURAR') { Write-Host 'Cancelado. No cambió nada.'; return }
    Write-Host 'Primero respaldo lo que hay ahora...'
    & "$PSScriptRoot\respaldar.ps1"
}

Use-AppPassword
try {
    # Always restored next to the real database first, so a bad backup cannot damage it.
    Invoke-AppSql postgres "DROP DATABASE IF EXISTS $scratch" | Out-Null
    Invoke-AppSql postgres "CREATE DATABASE $scratch" | Out-Null
    Invoke-Pg pg_restore @('-h', 'localhost', '-p', (Get-Setting 'DB_PORT'), '-U', $db, '-d', $scratch, '--no-owner', '--no-acl', '--exit-on-error', $dump)
    Write-Host "Usuarios: $(Invoke-AppSql $scratch 'SELECT count(*) FROM users') · Ventas: $(Invoke-AppSql $scratch 'SELECT count(*) FROM sales') · Compras: $(Invoke-AppSql $scratch 'SELECT count(*) FROM purchases')"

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
Wait-System
Write-Host "Listo. Se restauró el respaldo. Abre http://localhost:$(Get-Port)" -ForegroundColor Green
