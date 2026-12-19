# Shared by the local installation scripts (Windows PowerShell 5.1 or later).
$ErrorActionPreference = 'Stop'

# The overrides exist so a trial can run next to the real installation.
$Project = if ($env:LEAVENOPS_LOCAL_PROJECT) { $env:LEAVENOPS_LOCAL_PROJECT } else { 'leavenops_local' }
# The system runs from this folder, so the USB or the downloaded package can be removed after installing.
$InstallDir = if ($env:LEAVENOPS_LOCAL_HOME) { $env:LEAVENOPS_LOCAL_HOME } else { Join-Path $HOME 'LeavenOps' }
$Settings = Join-Path $InstallDir 'installation.settings'

function Invoke-Docker {
    & docker @args
    if ($LASTEXITCODE -ne 0) { throw "Docker falló (código $LASTEXITCODE). Revisa el mensaje de arriba." }
}

function Invoke-Compose {
    Invoke-Docker compose -p $Project --env-file $Settings -f (Join-Path $InstallDir 'compose.yml') @args
}

function Assert-Ready([switch]$Installed) {
    & docker version --format '{{.Server.Version}}' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop no está abierto. Ábrelo, espera a que diga "Running" y vuelve a intentar.' }
    if ($Installed -and -not (Test-Path $Settings)) { throw 'El sistema no está instalado aquí. Corre primero instalar.ps1.' }
}

function Get-Port {
    $line = Get-Content $Settings | Where-Object { $_ -like 'LOCAL_PORT=*' } | Select-Object -Last 1
    return $line.Substring('LOCAL_PORT='.Length)
}

function Wait-System {
    $url = "http://localhost:$(Get-Port)/api/health"
    for ($i = 0; $i -lt 60; $i++) {
        try { if ((Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200) { return } } catch { }
        Start-Sleep -Seconds 2
    }
    throw "El sistema no respondió en 2 minutos. Mira el error con: docker logs $Project-api-1"
}
