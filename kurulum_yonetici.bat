@echo off
setlocal
cd /d "%~dp0"

net session >nul 2>&1
if not %errorlevel%==0 (
    echo Yonetici izni isteniyor...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b 0
)

if not exist "%~dp0Dizgin.exe" (
    echo [HATA] Dizgin.exe bulunamadi. Once build.bat calistirin.
    pause
    exit /b 1
)

echo Dizgin UAC'siz baslangic gorevi kuruluyor...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "schtasks /delete /tn 'PerformansKontrol_AutoStart' /f 2>$null | Out-Null;" ^
  "$oldLnk = [Environment]::GetFolderPath('Desktop') + '\Performans Kontrol.lnk';" ^
  "if (Test-Path $oldLnk) { Remove-Item $oldLnk -Force };" ^
  "$exe = '%~dp0Dizgin.exe';" ^
  "$dir = '%~dp0'.TrimEnd('\');" ^
  "$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name;" ^
  "$action = New-ScheduledTaskAction -Execute $exe -Argument '--tray' -WorkingDirectory $dir;" ^
  "$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user;" ^
  "$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest;" ^
  "$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -MultipleInstances IgnoreNew;" ^
  "Register-ScheduledTask -TaskName 'Dizgin_AutoStart' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null;" ^
  "$ws = New-Object -ComObject WScript.Shell;" ^
  "$lnk = $ws.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\Dizgin.lnk');" ^
  "$lnk.TargetPath = $exe; $lnk.WorkingDirectory = $dir; $lnk.IconLocation = $exe + ',0'; $lnk.Description = 'Dizgin'; $lnk.Save();"

if errorlevel 1 (
    echo [HATA] Gorev Zamanlayici kurulumu basarisiz oldu.
    pause
    exit /b 1
)

echo Baslatiliyor...
schtasks /run /tn "Dizgin_AutoStart" >nul 2>&1
echo [TAMAM] Kurulum tamamlandi. Dizgin artik Windows acilisinda UAC sormadan sistem tepsisinde baslayacak.
echo Ipucu: Ayarlar ^> Kisisellestirme ^> Gorev Cubugu ^> Diger sistem tepsisi simgeleri kismindan 'Dizgin' simgesini acabilirsiniz.
pause
