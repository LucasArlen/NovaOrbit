# Compila o NovaLauncher. Precisa do SDK do .NET 10 e das ferramentas de C++ do Visual Studio.
# Com -Instalador, gera também o instalador (precisa do Inno Setup 6).
param([switch]$Instalador, [string]$Saida = "$PSScriptRoot\publicado")
$ErrorActionPreference = 'Stop'
$net = 'dotnet'
if ($env:DOTNET_ROOT -and (Test-Path "$env:DOTNET_ROOT\dotnet.exe")) { $net = "$env:DOTNET_ROOT\dotnet.exe" }
# O compilador nativo procura o vswhere por aqui.
$env:PATH = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer;$env:PATH"
& $net publish "$PSScriptRoot\src" -c Release -o $Saida
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (-not $Instalador) { exit }

$inno = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $inno)) { throw 'Instale o Inno Setup 6: https://jrsoftware.org/isdl.php' }
& "$PSScriptRoot\instalador\montar.ps1" -Origem $Saida
exit $LASTEXITCODE
