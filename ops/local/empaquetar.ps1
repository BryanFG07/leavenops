# Development computer only: builds the images and creates the installation package (folder and zip).
# The package holds no passwords or business data.
param([switch]$PermitirCambios)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program falló (código $LASTEXITCODE)." }
}

$commit = (Invoke-Checked git @('-C', $root, 'rev-parse', '--short', 'HEAD')).Trim()
$changes = Invoke-Checked git @('-C', $root, 'status', '--porcelain')
if ($changes -and -not $PermitirCambios) { throw 'Hay cambios sin commit. El paquete debe salir de una versión guardada.' }
$version = "$(Get-Date -Format 'yyyyMMdd-HHmm')-$commit"

$out = Join-Path $root "paquete\LeavenOps-$version"
New-Item -ItemType Directory -Force (Join-Path $out 'catalogo') | Out-Null
Invoke-Checked docker @('build', '--platform', 'linux/amd64', '-t', "leavenops/api:$version", (Join-Path $root 'backend'))
Invoke-Checked docker @('build', '--platform', 'linux/amd64', '-t', "leavenops/web:$version", (Join-Path $root 'frontend'))
Invoke-Checked docker @('save', '-o', (Join-Path $out 'imagenes.tar'), "leavenops/api:$version", "leavenops/web:$version", 'postgres:16-alpine')

# Listed one by one so a private file in this folder can never slip into the package.
foreach ($name in 'compose.yml', 'compose.native.yml', 'comun.ps1', 'instalar.ps1', 'respaldar.ps1', 'restaurar.ps1', 'programar-respaldo.ps1', 'Instalar.cmd', 'Respaldar.cmd') {
    Copy-Item (Join-Path $PSScriptRoot $name) $out
}
Copy-Item (Join-Path $PSScriptRoot 'catalogo\README.md') (Join-Path $out 'catalogo')
Copy-Item (Join-Path $root 'docs\es\instalacion-local.md') (Join-Path $out 'GUIA.md')
[IO.File]::WriteAllText((Join-Path $out 'VERSION'), $version)

Invoke-Checked "$env:SystemRoot\System32\tar.exe" @('-a', '-c', '-f', "$out.zip", '-C', (Join-Path $root 'paquete'), "LeavenOps-$version")
Write-Host "Paquete listo: $out.zip" -ForegroundColor Green
