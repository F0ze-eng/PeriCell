param([switch]$Taskbar)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\tools\compile.ps1"
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $null=New-Item -ItemType Directory -Path tests\bin -Force
    $dest=Join-Path $PSScriptRoot 'bin\OrderChecks.exe'
    & $PeriCompiler @PeriFlags /define:TESTS /target:exe /win32manifest:app.manifest /main:OrderChecks "/out:$dest" @PeriSources 'tests\OrderChecks.cs'
    if($LASTEXITCODE -ne 0){throw 'Cannot build order checks'}
    & $dest
    if($LASTEXITCODE -ne 0){throw 'Order checks failed'}
    if($Taskbar){
        & $dest --taskbar
        if($LASTEXITCODE -ne 0){throw 'Taskbar test failed'}
        $dock=Join-Path $PSScriptRoot 'bin\DockChecks.exe'
        & $PeriCompiler @PeriFlags /define:TESTS /target:exe /win32manifest:app.manifest /main:DockChecks "/out:$dock" @PeriSources 'tests\DockChecks.cs'
        if($LASTEXITCODE -ne 0){throw 'Cannot build embedded taskbar checks'}
        & $dock
        if($LASTEXITCODE -ne 0){throw 'Embedded taskbar test failed'}
    }
} finally {Pop-Location}
