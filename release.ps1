# Compila, testa e publica a versao que esta no AssemblyVersion de src\App.cs. Os apps instalados se atualizam por ela.
#   .\release.ps1 notas.md
param([Parameter(Mandatory)][string]$NotesFile)
$ErrorActionPreference = 'Stop'
$notes = (Resolve-Path $NotesFile).Path
Set-Location $PSScriptRoot

.\build.ps1
$version = (Get-Item LedController.exe).VersionInfo.FileVersion -replace '\.0$'
New-Item -ItemType Directory -Force dist | Out-Null
Compress-Archive -Force -Path LedController.exe, LICENSE, TERCEIROS.md, LICENSES -DestinationPath dist\LedController.zip
# O zip e para baixar; o exe solto e o .sha256 sao o que o atualizador procura.
[IO.File]::WriteAllText("$PSScriptRoot\dist\LedController.exe.sha256", (Get-FileHash LedController.exe -Algorithm SHA256).Hash.ToLower())
gh release create "v$version" LedController.exe dist\LedController.exe.sha256 dist\LedController.zip --title "LED Controller $version" --notes-file $notes
if ($LASTEXITCODE) { throw 'gh release falhou' }
