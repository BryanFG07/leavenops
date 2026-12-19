# First installation and later updates. Running it again keeps all the data.
# It runs from a git clone (builds the images here) or from the offline package (loads prebuilt images).
param([int]$Puerto = 8090)
. "$PSScriptRoot\comun.ps1"
Assert-Ready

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

$first = -not (Test-Path $Settings)
if ($first) {
    # Without its settings, the password of an existing database would be unknown.
    $volumes = @(Invoke-Docker volume ls --format '{{.Name}}')
    if ($volumes -contains "${Project}_db-data") {
        throw "Ya hay una base de datos instalada, pero falta el archivo $Settings. No sigas: recupera ese archivo o pide ayuda. Tus datos no se tocaron."
    }
    $business = (Read-Host 'Nombre del negocio').Trim()
    if (-not $business -or $business -match '["$\\]') { throw 'Escribe un nombre sin comillas, $ ni diagonal invertida.' }
    $name = (Read-Host 'Tu nombre').Trim()
    $email = (Read-Host 'Tu correo (con este vas a entrar)').Trim()
    if ($email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw 'Ese correo no es válido.' }
    $one = [Net.NetworkCredential]::new('', (Read-Host 'Contraseña (mínimo 12 caracteres)' -AsSecureString)).Password
    $two = [Net.NetworkCredential]::new('', (Read-Host 'Repite la contraseña' -AsSecureString)).Password
    if ($one.Length -lt 12) { throw 'La contraseña debe tener al menos 12 caracteres.' }
    if ($one -cne $two) { throw 'Las contraseñas no coinciden.' }

    $bytes = New-Object byte[] 32
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()
    $dbPassword = -join ($bytes | ForEach-Object { $_.ToString('x2') })
    Import-Images
    Copy-Program
    $lines = "APP_VERSION=$version", "DB_PASSWORD=$dbPassword", "BUSINESS_NAME=`"$business`"", "LOCAL_PORT=$Puerto"
    [IO.File]::WriteAllLines($Settings, $lines, (New-Object Text.UTF8Encoding $false))

    # Process variables only: the admin password never reaches a file.
    $env:INSTALL_ADMIN_NAME = $name
    $env:INSTALL_ADMIN_EMAIL = $email
    $env:INSTALL_ADMIN_PASSWORD = $one
}
else {
    Write-Host 'Ya está instalado: se respalda y se actualiza. Tus datos se conservan.'
    & (Join-Path $InstallDir 'respaldar.ps1')
    Import-Images
    Copy-Program
    $lines = Get-Content $Settings -Encoding UTF8 | ForEach-Object { if ($_ -like 'APP_VERSION=*') { "APP_VERSION=$version" } else { $_ } }
    [IO.File]::WriteAllLines($Settings, $lines, (New-Object Text.UTF8Encoding $false))
}

try {
    Invoke-Compose up -d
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
