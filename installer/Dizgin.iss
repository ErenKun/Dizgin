#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef TagName
  #define TagName "v" + AppVersion
#endif

[Setup]
AppId={{8D6B5E9A-3C42-4B7E-9A51-6E8B2D4C1F02}
AppName=Dizgin
AppVersion={#AppVersion}
AppVerName=Dizgin {#AppVersion}
AppPublisher=Eren Teknoloji
AppPublisherURL=https://linktr.ee/erennkun
AppSupportURL=https://github.com/ErenKun/Dizgin
AppUpdatesURL=https://github.com/ErenKun/Dizgin/releases
DefaultDirName={autopf}\Dizgin
DefaultGroupName=Dizgin
AllowNoIcons=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
SetupIconFile=..\dizgin.ico
UninstallDisplayIcon={app}\Dizgin.exe
OutputDir=..\release
OutputBaseFilename=Dizgin-{#TagName}-Setup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\Dizgin_SingleInstance_Mutex
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "Masaüstü kısayolu oluştur"; GroupDescription: "Ek görevler:"
Name: "autostart"; Description: "Windows açılışında UAC sormadan sistem tepsisinde başlat"; GroupDescription: "Ek görevler:"

[Files]
Source: "..\release\staging\Dizgin.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dizgin.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Dizgin"; Filename: "{app}\Dizgin.exe"; WorkingDir: "{app}"; IconFilename: "{app}\dizgin.ico"
Name: "{group}\Dizgin'i Kaldır"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Dizgin"; Filename: "{app}\Dizgin.exe"; WorkingDir: "{app}"; IconFilename: "{app}\dizgin.ico"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -Command ""$u=[System.Security.Principal.WindowsIdentity]::GetCurrent().Name; $a=New-ScheduledTaskAction -Execute '{app}\Dizgin.exe' -Argument '--tray' -WorkingDirectory '{app}'; $t=New-ScheduledTaskTrigger -AtLogOn -User $u; $p=New-ScheduledTaskPrincipal -UserId $u -LogonType Interactive -RunLevel Highest; $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -MultipleInstances IgnoreNew; Register-ScheduledTask -TaskName 'Dizgin_AutoStart' -Action $a -Trigger $t -Principal $p -Settings $s -Force | Out-Null"""; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\Dizgin.exe"; Description: "Dizgin'i şimdi başlat"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/delete /tn ""Dizgin_AutoStart"" /f"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveDizginAutoStart"
