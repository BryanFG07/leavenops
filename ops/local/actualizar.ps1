# Git clone only: downloads the latest version and updates. The installer backs up first and keeps the data.
. "$PSScriptRoot\comun.ps1"
Assert-Docker
Assert-Installed
& git -C $PSScriptRoot pull --ff-only
if ($LASTEXITCODE -ne 0) { throw 'No se pudo descargar la versión nueva. Revisa el internet. El sistema sigue igual que antes.' }
& "$PSScriptRoot\instalar.ps1"
