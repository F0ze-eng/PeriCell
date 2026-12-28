$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\tools\compile.ps1"
$opts=$PeriFlags+@('/define:TESTS','/define:MOCK','/target:exe')
function Invoke-OfflineSuite([string]$name,[string[]]$sources,[string]$main){
    $options=$opts
    if($main){$options+="/main:$main"}
    $dest=Join-Path $PSScriptRoot "bin\$name.exe"
    & $PeriCompiler @options "/out:$dest" @sources
    if ($LASTEXITCODE -ne 0) {throw "Cannot build $name"}
    & $dest
    if ($LASTEXITCODE -ne 0) {throw "Failed suite $name"}
    Write-Output "PASS $name"
}
Push-Location (Split-Path -Parent $PSScriptRoot)
try{
    $null=New-Item -ItemType Directory -Path tests\bin -Force
    Invoke-OfflineSuite State ($PeriSources+@('tests\StateChecks.cs')) 'StateChecks'
    Invoke-OfflineSuite Connections ($PeriSources+@('tests\ConnectionChecks.cs')) 'ConnectionChecks'
    Invoke-OfflineSuite Live ($PeriSources+@('tests\LiveChecks.cs')) 'LiveChecks'
    Invoke-OfflineSuite Mouse ($PeriSources+@('tests\MouseChecks.cs')) 'PeriCell.Smoke'
    Invoke-OfflineSuite Profiles ($PeriSources+@('tests\ProfileChecks.cs','tests\profiles\*.cs')) 'ProfileChecks'
    Invoke-OfflineSuite Audio ($PeriSources+@('tests\AudioChecks.cs')) 'AudioChecks'
    Invoke-OfflineSuite Inputs ($PeriSources+@('tests\InputChecks.cs')) 'InputChecks'
    Invoke-OfflineSuite Support ($PeriSources+@('tests\SupportChecks.cs')) 'SupportChecks'
    Invoke-OfflineSuite CompX @('CompX.cs','ReceiverStatus.cs','SharedBoards.cs','RuntimeFiles.cs','profiles\*.cs','profiles\Brands\*.cs','profiles\Buds\*.cs','tests\CompXChecks.cs') ''
    Invoke-OfflineSuite Asus @('Asus.cs','ReceiverStatus.cs','tests\AsusChecks.cs','tests\AsusMock.cs') ''
    Invoke-OfflineSuite More @('Extra.cs','ReceiverStatus.cs','tests\ExtraChecks.cs','tests\ExtraMock.cs') ''
    Invoke-OfflineSuite Receivers @('MoreKeys.cs','Rongyuan.cs','ReceiverStatus.cs','tests\ReceiverChecks.cs') ''
} finally {Pop-Location}
