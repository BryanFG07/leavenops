# First installation and later updates. Running it again keeps all the data.
# It runs from a git clone (builds the images here) or from the offline package (loads prebuilt images).
# The data lives either in a PostgreSQL installed on Windows (-Base windows, safe from Docker resets) or in a
# Docker container (-Base docker, quicker to try). Without -Base, the first installation asks.
param([int]$Puerto = 8090, [ValidateSet('windows', 'docker')][string]$Base)
. "$PSScriptRoot\comun.ps1"
Assert-Docker

$images = Join-Path $PSScriptRoot 'imagenes.tar'
$repo = Join-Path $PSScriptRoot '..\..'
$packaged = Test-Path $images
if ($packaged) { $version = (Get-Content (Join-Path $PSScriptRoot 'VERSION') -TotalCount 1).Trim() }
elseif (Test-Path (Join-Path $repo 'backend\Dockerfile')) { $version = Get-Date -Format 'yyyyMMdd-HHmmss' }
else { throw 'Corre este archivo desde la carpeta del proyecto o del paquete.' }

# Ends with the images available as leavenops/api and leavenops/web, tagged with $version.
function Import-Images {
    if ($packaged) {
        Write-Host 'Cargando el sistema. Tarda unos minutos...'
        Invoke-Docker load -i $images
        return
    }
    Write-Host 'Construyendo el sistema. La primera vez puede tardar 10 minutos o más...'
    Invoke-Docker build -t "leavenops/api:$version" (Join-Path $repo 'backend')
    Invoke-Docker build -t "leavenops/web:$version" (Join-Path $repo 'frontend')
}

function Copy-Program {
    New-Item -ItemType Directory -Force (Join-Path $InstallDir 'catalogo') | Out-Null
    Get-ChildItem $PSScriptRoot -File | Where-Object { $_.Name -ne 'imagenes.tar' } | Copy-Item -Destination $InstallDir -Force
    Copy-Item (Join-Path $PSScriptRoot 'catalogo\*') (Join-Path $InstallDir 'catalogo') -Force
}

function Write-Settings([string[]]$Lines) {
    [IO.File]::WriteAllLines($Settings, $Lines, (New-Object Text.UTF8Encoding $false))
}

# Addresses PostgreSQL listens on that other devices could reach.
function Get-OpenListeners([int]$Port) {
    @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Where-Object { $_.LocalAddress -notin '127.0.0.1', '::1' })
}

function Invoke-AdminSql([string]$Sql) {
    Invoke-Pg psql @('-h', 'localhost', '-p', $dbPort, '-U', $superUser, '-d', 'postgres', '-v', 'ON_ERROR_STOP=1', '-q', '-tA', '-c', $Sql)
}

# PostgreSQL's installer makes it listen on every network address. The system only needs this computer.
function Close-ToNetwork {
    if ((Get-OpenListeners $dbPort).Count -eq 0) { return }
    Write-Host 'PostgreSQL está abierto a la red. Lo dejo solo para esta computadora...'
    $dataDir = (Invoke-AdminSql 'SHOW data_directory').Trim().Replace('/', '\')
    $service = Get-CimInstance Win32_Service | Where-Object { $_.PathName -like '*pg_ctl*' -and $_.PathName -like "*$dataDir*" } |
        Select-Object -First 1
    if (-not $service) { throw "No encontré el servicio de PostgreSQL de $dataDir. No cambié nada." }
    Invoke-AdminSql "ALTER SYSTEM SET listen_addresses = 'localhost'" | Out-Null
    Write-Host 'Windows te pedirá permiso para reiniciar PostgreSQL. Acepta.' -ForegroundColor Yellow
    $restart = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
        -ArgumentList "-NoProfile -Command Restart-Service -Name '$($service.Name)' -Force"
    if ($restart.ExitCode -ne 0) { throw 'No se pudo reiniciar PostgreSQL. Reinicia la computadora y corre Instalar otra vez.' }
    for ($i = 0; $i -lt 30 -and (Get-OpenListeners $dbPort).Count -gt 0; $i++) { Start-Sleep -Seconds 1 }
    if ((Get-OpenListeners $dbPort).Count -gt 0) { throw 'PostgreSQL sigue abierto a la red. No sigas y pide ayuda.' }
}

$first = -not (Test-Path $Settings)
function New-Secret {
    $bytes = New-Object byte[] 32
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()
    return -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

# The questions every installation asks. The admin password goes to process variables only, never to a file.
function Read-Owner {
    $script:business = (Read-Host 'Nombre del negocio').Trim()
    if (-not $script:business -or $script:business -match '["$\\]') { throw 'Escribe un nombre sin comillas, $ ni diagonal invertida.' }
    $name = (Read-Host 'Tu nombre').Trim()
    $email = (Read-Host 'Tu correo (con este vas a entrar)').Trim()
    if ($email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw 'Ese correo no es válido.' }
    $one = [Net.NetworkCredential]::new('', (Read-Host 'Contraseña (mínimo 12 caracteres)' -AsSecureString)).Password
    $two = [Net.NetworkCredential]::new('', (Read-Host 'Repite la contraseña' -AsSecureString)).Password
    if ($one.Length -lt 12) { throw 'La contraseña debe tener al menos 12 caracteres.' }
    if ($one -cne $two) { throw 'Las contraseñas no coinciden.' }
    $env:INSTALL_ADMIN_NAME = $name
    $env:INSTALL_ADMIN_EMAIL = $email
    $env:INSTALL_ADMIN_PASSWORD = $one
}

$first = -not (Test-Path $Settings)
if ($first -and -not $Base) {
    Write-Host '¿Dónde guardo los datos?'
    Write-Host '  1 = PostgreSQL de Windows. Recomendado para el uso diario: si Docker falla, los datos siguen ahí.'
    Write-Host '  2 = Dentro de Docker. Para probar rápido: no hay que instalar PostgreSQL.'
    $Base = switch ((Read-Host 'Escribe 1 o 2').Trim()) { '1' { 'windows' } '2' { 'docker' } default { throw 'Escribe 1 o 2.' } }
}
$volumes = if ($first) { @(Invoke-Docker volume ls --format '{{.Name}}') } else { @() }

if ($first -and $Base -eq 'docker') {
    $script:InstallMode = 'docker'
    # Without its settings, the password of an existing database would be unknown.
    if ($volumes -contains "${Project}_db-data") {
        throw "Ya hay una base de datos instalada, pero falta el archivo $Settings. No sigas: recupera ese archivo o pide ayuda. Tus datos no se tocaron."
    }
    Read-Owner
    $dbPassword = New-Secret
    Import-Images
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    Copy-Program
    Write-Settings @('DB_MODE=docker', "APP_VERSION=$version", "DB_PASSWORD=$dbPassword", "BUSINESS_NAME=`"$business`"", "LOCAL_PORT=$Puerto")
}
elseif ($first) {
    $script:InstallMode = 'windows'
    # Data left inside Docker by a "docker" installation must be moved with a backup, not hidden.
    if ($volumes -contains "${Project}_db-data") {
        Write-Host 'Hay datos de una instalación dentro de Docker. Se quedan ahí, sin cambios.' -ForegroundColor Yellow
        Write-Host 'Para pasarlos, sigue la sección "Pasar de Docker a PostgreSQL de Windows" de la guía.'
        if ((Read-Host '¿Ya hiciste el respaldo de esa instalación? Escribe SI para seguir') -cne 'SI') {
            throw 'Cancelado. No cambió nada.'
        }
    }
    $bin = Find-PgBin
    $answer = (Read-Host 'Puerto de PostgreSQL (Enter = 5433)').Trim()
    $dbPort = if ($answer) { [int]$answer } else { 5433 }
    $owners = @(Get-NetTCPConnection -LocalPort $dbPort -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName })
    if ($owners.Count -eq 0) { throw "PostgreSQL no responde en el puerto $dbPort. Revisa que esté instalado y el puerto que elegiste." }
    if ($owners | Where-Object { $_ -match 'docker|wslrelay|vpnkit' }) {
        throw "El puerto $dbPort es de una base dentro de Docker, no del PostgreSQL de Windows. Usa el puerto que elegiste al instalar PostgreSQL."
    }

    Read-Owner

    # The postgres password is used once, to create the system's own user and database. It is never saved.
    $superUser = 'postgres'
    $superPassword = [Net.NetworkCredential]::new('', (Read-Host 'Contraseña del usuario postgres (la que pusiste al instalar PostgreSQL)' -AsSecureString)).Password
    $dbName = if ($env:LEAVENOPS_LOCAL_DB) { $env:LEAVENOPS_LOCAL_DB } else { 'leavenops' }
    if ($dbName -notmatch '^[a-z][a-z0-9_]{0,40}$') { throw 'Nombre de base inválido.' }
    $env:PGPASSWORD = $superPassword
    try {
        & (Join-Path $bin 'psql.exe') -h localhost -p $dbPort -U $superUser -d postgres -tA -c 'SELECT 1' 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'La contraseña de postgres no es correcta, o el puerto no es el de PostgreSQL. No cambié nada.' }
        $server = [int](Invoke-AdminSql 'SHOW server_version_num').Trim()
        if ($server -lt 160000) { throw 'Se necesita PostgreSQL 16 o más nuevo.' }
        $client = [int](((& (Join-Path $bin 'psql.exe') --version) -replace '^\D+(\d+).*$', '$1'))
        if ($client * 10000 -lt $server - ($server % 10000)) { throw 'Las herramientas de PostgreSQL son más viejas que el servidor. Actualiza PostgreSQL.' }
        $exists = (Invoke-AdminSql "SELECT (SELECT count(*) FROM pg_roles WHERE rolname = '$dbName') + (SELECT count(*) FROM pg_database WHERE datname IN ('$dbName', '${dbName}_restore'))").Trim()
        if ($exists -ne '0') {
            throw "Ya existe una base o un usuario '$dbName' en PostgreSQL, pero falta el archivo $Settings. No sigas: recupera ese archivo o pide ayuda. No cambié nada."
        }
        Close-ToNetwork
    }
    finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

    # The slow step goes before anything is created, so a failed build leaves PostgreSQL untouched.
    Import-Images

    $dbPassword = New-Secret
    $env:PGPASSWORD = $superPassword
    try {
        # CREATEDB lets backups be tested in a temporary database next to the real one.
        Invoke-AdminSql "CREATE ROLE $dbName LOGIN CREATEDB PASSWORD '$dbPassword'" | Out-Null
        Invoke-AdminSql "CREATE DATABASE $dbName OWNER $dbName" | Out-Null
        Invoke-AdminSql "REVOKE ALL ON DATABASE $dbName FROM PUBLIC" | Out-Null
    }
    finally {
        Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
        $superPassword = $null
    }

    $attachments = Join-Path $DataDir 'comprobantes'
    $keys = Join-Path $DataDir 'llaves'
    New-Item -ItemType Directory -Force $InstallDir, $attachments, $keys | Out-Null
    Copy-Program
    Write-Settings @('DB_MODE=windows', "APP_VERSION=$version", "DB_PORT=$dbPort", "DB_NAME=$dbName", "DB_PASSWORD=$dbPassword",
        "BUSINESS_NAME=`"$business`"", "LOCAL_PORT=$Puerto", "ATTACHMENTS_DIR='$attachments'", "KEYS_DIR='$keys'")
}
else {
    Assert-Installed
    if ($Base -and $Base -ne (Get-Mode)) { throw "Ya está instalado con la opción $(Get-Mode). Para cambiar, sigue la guía." }
    Write-Host 'Ya está instalado: se respalda y se actualiza. Tus datos se conservan.'
    if ((Get-Mode) -eq 'windows') { & (Join-Path $PSScriptRoot 'respaldar.ps1') }
    elseif (@(Invoke-Docker volume ls --format '{{.Name}}') -contains "${Project}_db-data") {
        & (Join-Path $PSScriptRoot 'respaldar.ps1')
    }
    else {
        # A Docker Desktop reset deleted the data; the settings survived, so the system comes back empty.
        Write-Host 'Los datos que estaban en Docker ya no existen (¿se reseteó Docker?). Lo instalo vacío.' -ForegroundColor Yellow
        Write-Host 'Al terminar, restaura tu último respaldo con -Aplicar (Parte 5 de la guía).' -ForegroundColor Yellow
    }
    if ((Get-Mode) -eq 'windows') {
        # After a Docker Desktop reset the folders are still there; this only covers a deleted one.
        New-Item -ItemType Directory -Force (Get-Setting 'ATTACHMENTS_DIR'), (Get-Setting 'KEYS_DIR') | Out-Null
    }
    Import-Images
    Copy-Program
    Write-Settings @(Get-Content $Settings -Encoding UTF8 | ForEach-Object { if ($_ -like 'APP_VERSION=*') { "APP_VERSION=$version" } else { $_ } })
}

try {
    Invoke-Compose up -d --remove-orphans
    Wait-System
}
finally {
    Remove-Item Env:INSTALL_ADMIN_NAME, Env:INSTALL_ADMIN_EMAIL, Env:INSTALL_ADMIN_PASSWORD -ErrorAction SilentlyContinue
}
if ($first) {
    # Recreate the API so its container no longer carries the password either.
    Invoke-Compose up -d
    Wait-System
}
Write-Host ''
Write-Host "Listo. Abre http://localhost:$(Get-Port)" -ForegroundColor Green
