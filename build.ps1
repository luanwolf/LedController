# Testa e compila com o compilador C# que ja vem no Windows. Saida: LedController.exe
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$opts = '/nologo', '/codepage:65001', '/platform:x64', '/optimize+', '/warnaserror+', '/r:System.Web.Extensions.dll', '/r:System.Management.dll'

$test = Join-Path $env:TEMP 'LedController.SelfTest.exe'
& $csc $opts /target:exe /main:SelfTest "/out:$test" src\*.cs tests\*.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar o autoteste' }
& $test
if ($LASTEXITCODE) { throw 'Autoteste falhou' }

# Modulo assinado do PawnIO, embutido no exe quando presente.
$module = if (Test-Path SmbusPIIX4.bin) { '/resource:SmbusPIIX4.bin' } else { Write-Warning 'Sem SmbusPIIX4.bin: o exe so fara a previa'; @() }
& $csc $opts /target:winexe /win32manifest:app.manifest /win32icon:app.ico /resource:app.ico /resource:devices.txt $module /out:LedController.exe src\*.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar' }
Get-Item LedController.exe | Select-Object Name, Length
