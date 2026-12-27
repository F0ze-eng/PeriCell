param([string]$OutDir=(Join-Path $PSScriptRoot "bin"))
$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319"
$csc=Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) {throw 'Requires Windows x64 with .NET Framework 4.8.'}
$wpf=Join-Path $fx "WPF"
$null=New-Item -ItemType Directory -Force -Path $OutDir
$exe=Join-Path (Resolve-Path -LiteralPath $OutDir).Path "PeriCell.exe"
$libs=@("/r:System.Web.Extensions.dll","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.Xaml.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\WindowsBase.dll")
Push-Location $PSScriptRoot
try {
  & $csc /nologo /utf8output /codepage:65001 /target:winexe /platform:x64 /optimize+ /debug- /win32manifest:app.manifest /win32icon:PeriCell.ico "/out:$exe" @libs *.cs
  if($LASTEXITCODE -ne 0){throw "Build failed ($LASTEXITCODE)"}
  Write-Output "Built $exe"
} finally {Pop-Location}
