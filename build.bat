@echo off
setlocal
cd /d "%~dp0"

set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
if not exist "%CSC%" (
    echo [HATA] csc.exe bulunamadi: %CSC%
    pause
    exit /b 1
)

echo Derleniyor: Dizgin.exe ...
"%CSC%" ^
  -nologo ^
  -target:winexe ^
  -platform:x64 ^
  -optimize+ ^
  -codepage:65001 ^
  -utf8output ^
  -win32manifest:src\app.manifest ^
  -win32icon:dizgin.ico ^
  -resource:logo.png,Dizgin.logo.png ^
  -out:Dizgin.exe ^
  -r:System.dll ^
  -r:System.Drawing.dll ^
  -r:System.Windows.Forms.dll ^
  -r:System.Core.dll ^
  -r:System.Xaml.dll ^
  -r:"%WPF%\WindowsBase.dll" ^
  -r:"%WPF%\PresentationCore.dll" ^
  -r:"%WPF%\PresentationFramework.dll" ^
  src\AssemblyInfo.cs ^
  src\Program.cs ^
  src\Models.cs ^
  src\Theme.cs ^
  src\IconFactory.cs ^
  src\PowerService.cs ^
  src\TelemetryService.cs ^
  src\TaskSchedulerService.cs ^
  src\MainWindow.cs

if errorlevel 1 (
    echo [HATA] Derleme basarisiz oldu.
    exit /b 1
)

echo [BASARILI] Dizgin.exe olusturuldu.
exit /b 0
