@echo off
setlocal
pushd "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "MD=%SystemRoot%\System32\WinMetadata"
set "KIT=tools\roslyn"
if not exist "%FX%\WPF\PresentationCore.dll" goto :missing
if not exist "%KIT%\csc.exe" goto :missing
if not exist "%MD%\Windows.Devices.winmd" goto :missing
if not exist "bin" mkdir "bin"
"%KIT%\csc.exe" /nologo /utf8output /codepage:65001 /langversion:13.0 /platform:x64 /debug- /optimize+ /deterministic+ "/pathmap:%CD%=PeriCell" ^
 "/r:%FX%\System.Web.Extensions.dll" "/r:%FX%\System.Drawing.dll" "/r:%FX%\System.Windows.Forms.dll" "/r:%FX%\System.Xaml.dll" ^
 "/r:%FX%\System.Runtime.dll" "/r:%FX%\System.Runtime.WindowsRuntime.dll" "/r:%FX%\System.Runtime.InteropServices.WindowsRuntime.dll" ^
 "/r:%FX%\System.Numerics.dll" "/r:%FX%\System.IO.dll" "/r:%FX%\System.Threading.Tasks.dll" "/r:%FX%\System.Collections.dll" ^
 "/r:%FX%\WPF\PresentationCore.dll" "/r:%FX%\WPF\PresentationFramework.dll" "/r:%FX%\WPF\WindowsBase.dll" ^
 "/r:%MD%\Windows.Foundation.winmd" "/r:%MD%\Windows.Devices.winmd" "/r:%MD%\Windows.Storage.winmd" ^
 "/r:%MD%\Windows.Networking.winmd" "/r:%MD%\Windows.System.winmd" "/r:%MD%\Windows.Security.winmd" ^
 /r:%KIT%\System.Memory.dll /resource:%KIT%\System.Memory.dll,PeriCell.Bcl.System.Memory.dll ^
 /r:%KIT%\System.Buffers.dll /resource:%KIT%\System.Buffers.dll,PeriCell.Bcl.System.Buffers.dll ^
 /r:%KIT%\System.Numerics.Vectors.dll /resource:%KIT%\System.Numerics.Vectors.dll,PeriCell.Bcl.System.Numerics.Vectors.dll ^
 /r:%KIT%\System.Runtime.CompilerServices.Unsafe.dll /resource:%KIT%\System.Runtime.CompilerServices.Unsafe.dll,PeriCell.Bcl.System.Runtime.CompilerServices.Unsafe.dll ^
 /target:winexe /win32manifest:app.manifest /win32icon:PeriCell.ico /out:bin\PeriCell.exe *.cs profiles\*.cs profiles\Brands\*.cs profiles\Buds\*.cs
set "RESULT=%ERRORLEVEL%"
if "%RESULT%"=="0" echo Built bin\PeriCell.exe
popd
exit /b %RESULT%
:missing
echo Extract all files. Requires Windows 10/11 x64 and .NET Framework 4.8.
popd
exit /b 1
