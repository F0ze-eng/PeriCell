@echo off
setlocal
pushd "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Requires .NET Framework 4.8 on Windows x64.
  popd
  exit /b 1
)
if not exist "bin" mkdir "bin"
"%FX%\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /platform:x64 /optimize+ /debug- /win32manifest:app.manifest /win32icon:PeriCell.ico /out:bin\PeriCell.exe /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll "/r:%FX%\WPF\PresentationCore.dll" "/r:%FX%\WPF\PresentationFramework.dll" "/r:%FX%\WPF\WindowsBase.dll" *.cs
set "BUILD_RC=%ERRORLEVEL%"
if "%BUILD_RC%"=="0" echo Built bin\PeriCell.exe
popd
exit /b %BUILD_RC%
