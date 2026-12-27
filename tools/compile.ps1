# Common C# compiler flags for .NET Framework 4.8 and Windows 10/11.
$PeriRoot=Split-Path -Parent $PSScriptRoot
$PeriKit=Join-Path $PSScriptRoot 'roslyn'
$PeriCompiler=Join-Path $PeriKit 'csc.exe'
$PeriFx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$PeriSdk=Join-Path $env:windir 'System32\WinMetadata'
$PeriFlags=@('/nologo','/utf8output','/codepage:65001','/langversion:13.0','/platform:x64','/debug-','/optimize+','/deterministic+',"/pathmap:$PeriRoot=PeriCell")
foreach($lib in @('System.Web.Extensions','System.Drawing','System.Windows.Forms','System.Xaml','System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.Numerics','System.IO','System.Threading.Tasks','System.Collections')){
    $PeriFlags+="/r:$PeriFx\$lib.dll"
}
foreach($lib in @('PresentationCore','PresentationFramework','WindowsBase')){$PeriFlags+="/r:$PeriFx\WPF\$lib.dll"}
foreach($lib in @('Foundation','Devices','Storage','Networking','System','Security')){$PeriFlags+="/r:$PeriSdk\Windows.$lib.winmd"}
foreach($lib in @('System.Memory','System.Buffers','System.Numerics.Vectors','System.Runtime.CompilerServices.Unsafe')){
    $PeriFlags+="/r:$PeriKit\$lib.dll"
    $PeriFlags+="/resource:$PeriKit\$lib.dll,PeriCell.Bcl.$lib.dll"
}
$PeriSources=@('*.cs','profiles\*.cs','profiles\Brands\*.cs','profiles\Buds\*.cs')
