param([string]$OutDir=(Join-Path $PSScriptRoot "bin"))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'tools\compile.ps1')
if (!(Test-Path -LiteralPath $PeriCompiler)) {throw 'Extract the complete source, including tools\roslyn.'}
$null=New-Item -ItemType Directory -Force -Path $OutDir
$exe=Join-Path (Resolve-Path -LiteralPath $OutDir).Path "PeriCell.exe"
Push-Location $PSScriptRoot
try {
  & $PeriCompiler @PeriFlags /target:winexe /win32manifest:app.manifest /win32icon:PeriCell.ico "/out:$exe" @PeriSources
  if($LASTEXITCODE -ne 0){throw "Build failed ($LASTEXITCODE)"}
  Write-Output "Built $exe"
} finally {Pop-Location}
