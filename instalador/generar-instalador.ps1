# Genera el ejecutable (un solo .exe, sin necesidad de instalar .NET) y el instalador.
# Uso: clic derecho > "Ejecutar con PowerShell", o:  powershell -ExecutionPolicy Bypass -File instalador\generar-instalador.ps1
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
Set-Location $raiz

Write-Host "1/3 Pruebas..." -ForegroundColor Cyan
dotnet test TiendaBolsas.Tests -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Hay pruebas que fallan. No se genera el instalador." }

Write-Host "2/3 Publicando TiendaBolsas.exe..." -ForegroundColor Cyan
if (Test-Path publicar) { Remove-Item publicar -Recurse -Force }
dotnet publish TiendaBolsas.App -c Release -o publicar --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Falló la publicación." }

Write-Host "3/3 Creando el instalador..." -ForegroundColor Cyan
$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Falta Inno Setup 6. Instálalo con: winget install JRSoftware.InnoSetup" }
& $iscc /Q instalador\TiendaBolsas.iss
if ($LASTEXITCODE -ne 0) { throw "Falló Inno Setup." }

$salida = Get-ChildItem instalador\Salida\*.exe | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host "Listo: $($salida.FullName)" -ForegroundColor Green
