$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $fx 'csc.exe'
$wpf=Join-Path $fx 'WPF'
$libs=@("/r:System.Web.Extensions.dll","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.Xaml.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\WindowsBase.dll")
$opts=@('/nologo','/utf8output','/codepage:65001','/define:TESTS','/define:MOCK','/target:exe','/platform:x64')
function Invoke-OfflineSuite([string]$name,[string[]]$sources,[string]$main){
    $options=$opts+$libs
    if($main){$options+="/main:$main"}
    $dest=Join-Path $PSScriptRoot "bin\$name.exe"
    & $compiler @options "/out:$dest" @sources
    if ($LASTEXITCODE -ne 0) {throw "Cannot build $name"}
    & $dest
    if ($LASTEXITCODE -ne 0) {throw "Failed suite $name"}
    Write-Output "PASS $name"
}
Push-Location (Split-Path -Parent $PSScriptRoot)
try{
    $null=New-Item -ItemType Directory -Path tests\bin -Force
    Invoke-OfflineSuite State @('*.cs','tests\StateChecks.cs') 'StateChecks'
    Invoke-OfflineSuite Mouse @('*.cs','tests\MouseChecks.cs') 'PeriCell.Smoke'
    Invoke-OfflineSuite CompX @('CompX.cs','tests\CompXChecks.cs') ''
    Invoke-OfflineSuite Asus @('Asus.cs','tests\AsusChecks.cs','tests\AsusMock.cs') ''
    Invoke-OfflineSuite More @('Extra.cs','tests\ExtraChecks.cs','tests\ExtraMock.cs') ''
    Invoke-OfflineSuite Receivers @('MoreKeys.cs','Rongyuan.cs','tests\ReceiverChecks.cs') ''
} finally {Pop-Location}
