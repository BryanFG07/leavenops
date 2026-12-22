# Shared by the local installation scripts (Windows PowerShell 5.1 or later).
$ErrorActionPreference = 'Stop'

# The overrides exist so a trial can run next to the real installation.
$Project = if ($env:LEAVENOPS_LOCAL_PROJECT) { $env:LEAVENOPS_LOCAL_PROJECT } else { 'leavenops_local' }
# The system runs from this folder, so the USB or the downloaded package can be removed after installing.
$InstallDir = if ($env:LEAVENOPS_LOCAL_HOME) { $env:LEAVENOPS_LOCAL_HOME } else { Join-Path $HOME 'LeavenOps' }
# 'windows' option: receipts and login keys in normal folders, so they survive a Docker Desktop reset.
$DataDir = if ($env:LEAVENOPS_LOCAL_DATA) { $env:LEAVENOPS_LOCAL_DATA } else { Join-Path $HOME 'LeavenOps-Datos' }
$Settings = Join-Path $InstallDir 'installation.settings'
$Tar = Join-Path $env:SystemRoot 'System32\tar.exe'

function Invoke-Docker {
    & docker @args
    if ($LASTEXITCODE -ne 0) { throw "Docker falló (código $LASTEXITCODE). Revisa el mensaje de arriba." }
}

# Where the database lives: 'windows' (PostgreSQL installed on Windows) or 'docker' (a container).
# Installations made before this choice existed have no DB_MODE and use Docker.
function Get-Mode {
    if ($script:InstallMode) { return $script:InstallMode }
    $mode = Get-Setting 'DB_MODE'
    if ($mode) { return $mode } else { return 'docker' }
}

function Invoke-Compose {
    $file = if ((Get-Mode) -eq 'windows') { 'compose.native.yml' } else { 'compose.yml' }
    Invoke-Docker compose -p $Project --env-file $Settings -f (Join-Path $InstallDir $file) @args
}

function Assert-Docker {
    & docker version --format '{{.Server.Version}}' 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop no está abierto. Ábrelo, espera a que diga "Engine running" y vuelve a intentar.' }
}

function Assert-Installed {
    if (-not (Test-Path $Settings)) { throw 'El sistema no está instalado aquí. Corre primero Instalar.' }
}

# Values are written by the installer as NAME=value, NAME="value" or NAME='value'.
function Get-Setting([string]$Name) {
    $line = Get-Content $Settings -Encoding UTF8 | Where-Object { $_ -like "$Name=*" } | Select-Object -Last 1
    if (-not $line) { return $null }
    return $line.Substring($Name.Length + 1).Trim().Trim('"', "'")
}

function Get-Port { return Get-Setting 'LOCAL_PORT' }

# The newest PostgreSQL installed with the official Windows installer, or LEAVENOPS_PG_BIN.
function Find-PgBin {
    $bin = $env:LEAVENOPS_PG_BIN
    if (-not $bin) {
        $bin = Get-ChildItem (Join-Path $env:ProgramFiles 'PostgreSQL') -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^\d+$' -and (Test-Path (Join-Path $_.FullName 'bin\psql.exe')) } |
            Sort-Object { [int]$_.Name } -Descending | Select-Object -First 1 |
            ForEach-Object { Join-Path $_.FullName 'bin' }
    }
    if (-not $bin -or -not (Test-Path (Join-Path $bin 'psql.exe'))) {
        throw 'No encontré PostgreSQL. Instálalo primero (Parte 1 de la guía).'
    }
    return $bin
}

function Invoke-Pg([string]$Program, [string[]]$Arguments) {
    & (Join-Path (Find-PgBin) "$Program.exe") @Arguments
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL ($Program) falló (código $LASTEXITCODE). Revisa el mensaje de arriba." }
}

# Runs one SQL statement as the system's own database user and returns the result.
function Invoke-AppSql([string]$Database, [string]$Sql) {
    Invoke-Pg psql @('-h', 'localhost', '-p', (Get-Setting 'DB_PORT'), '-U', (Get-Setting 'DB_NAME'), '-d', $Database,
        '-v', 'ON_ERROR_STOP=1', '-q', '-tA', '-c', $Sql)
}

# PostgreSQL tools read the password from this variable; it only lives in this process.
function Use-AppPassword {
    $env:PGPASSWORD = Get-Setting 'DB_PASSWORD'
    # Hides harmless notices such as "database does not exist, skipping".
    $env:PGOPTIONS = '-c client_min_messages=warning'
}

function Wait-System {
    $url = "http://localhost:$(Get-Port)/api/health"
    for ($i = 0; $i -lt 60; $i++) {
        try { if ((Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { return } } catch { }
        Start-Sleep -Seconds 2
    }
    throw "El sistema no respondió en 2 minutos. Mira el error con: docker logs $Project-api-1"
}
