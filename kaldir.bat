@echo off
setlocal
cd /d "%~dp0"

net session >nul 2>&1
if not %errorlevel%==0 (
    echo Yonetici izni isteniyor...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b 0
)

schtasks /delete /tn "Dizgin_AutoStart" /f >nul 2>&1
schtasks /delete /tn "PerformansKontrol_AutoStart" /f >nul 2>&1
powershell -NoProfile -Command "$d = [Environment]::GetFolderPath('Desktop'); foreach ($n in @('Dizgin.lnk','Performans Kontrol.lnk')) { $p = Join-Path $d $n; if (Test-Path $p) { Remove-Item $p -Force } }"
echo [TAMAM] Dizgin baslangic gorevi ve masaustu kisayolu kaldirildi. Proje klasorune dokunulmadi.
pause
