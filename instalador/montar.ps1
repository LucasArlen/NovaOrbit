# Junta a janela (Janela.xaml) e a parte que copia os arquivos (nova.iss) num só instalador.
# A janela usa o compilador e o .NET Framework que já vêm no Windows. -Prova é só para os testes.
param([Parameter(Mandatory)][string]$Origem, [string]$Destino, [ValidateSet('', 'PROVA', 'ENSAIO')][string]$Prova = '')
$ErrorActionPreference = 'Stop'
if (-not $Destino) { $Destino = "$PSScriptRoot\NovaLauncher-Instalador.exe" }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('NovaMontar-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
function New-Window([string]$exe, [string[]]$more) {
    & "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ "/out:$exe" "/lib:$fw\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll `
        "/win32icon:$PSScriptRoot\..\src\nova.ico" "/win32manifest:$PSScriptRoot\janela.manifest" "/resource:$PSScriptRoot\Janela.xaml,Janela.xaml" "/resource:$PSScriptRoot\..\src\nova.ico,nova.ico" "$PSScriptRoot\Janela.cs" "$tmp\versao.cs" $more
    if ($LASTEXITCODE -ne 0) { throw 'A janela não compilou.' }
}
try {
    $iss = Get-Content "$PSScriptRoot\nova.iss" -Raw -Encoding UTF8
    $versao = [regex]::Match($iss, '#define Versao "([\d.]+)"').Groups[1].Value
    "[assembly: System.Reflection.AssemblyVersion(`"$versao.0`")] [assembly: System.Reflection.AssemblyFileVersion(`"$versao.0`")]" | Out-File "$tmp\versao.cs" -Encoding utf8
    $more = @(); $file = "$PSScriptRoot\nova.iss"
    if ($Prova) {
        $more = @("/define:$Prova"); $file = "$PSScriptRoot\prova.tmp.iss"
        $iss.Replace('{{7B0C6E52-3A0E-4C57-9C41-5E0D1E0A7F10}', '{{11111111-2222-4333-8444-555555555555}').Replace('AppName=NovaLauncher', 'AppName=Nova prova') | Out-File $file -Encoding utf8
    }
    New-Window "$tmp\NovaLauncher-Remover.exe" $more
    & "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" "/DOrigem=$Origem" "/DSaida=$tmp" /Q $file
    if ($LASTEXITCODE -ne 0) { throw 'O Inno Setup falhou.' }
    New-Window $Destino ($more + "/resource:$tmp\interno.exe,interno.exe")
    if ($Prova) { Copy-Item "$tmp\NovaLauncher-Remover.exe" ([IO.Path]::ChangeExtension($Destino, '.remover.exe')) }
} finally { Remove-Item $tmp -Recurse -Force; if ($Prova) { Remove-Item "$PSScriptRoot\prova.tmp.iss" -ErrorAction SilentlyContinue } }
