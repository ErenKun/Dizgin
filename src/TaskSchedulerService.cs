using System;
using System.Diagnostics;
using System.IO;

namespace PerformansKontrol
{
    public static class TaskSchedulerService
    {
        public const string TaskName = "Dizgin_AutoStart";
        private const string LegacyTaskName = "PerformansKontrol_AutoStart";

        private static readonly string SchtasksPath =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe");

        private static readonly string PowerShellPath =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");

        public static bool IsAutoStartInstalled()
        {
            string output;
            string error;
            return RunCommand(SchtasksPath, "/query /tn \"" + TaskName + "\"", out output, out error);
        }

        public static bool IsAutoStartInstalledForCurrentExe()
        {
            string output;
            string error;
            if (!RunCommand(SchtasksPath, "/query /tn \"" + TaskName + "\" /xml", out output, out error))
            {
                return false;
            }

            string commandPath = ExtractCommandFromTaskXml(output);
            if (string.IsNullOrEmpty(commandPath))
            {
                return false;
            }

            try
            {
                string currentExe = Path.GetFullPath(PowerService.GetExecutablePath());
                string taskExe = Path.GetFullPath(commandPath);
                return string.Equals(currentExe, taskExe, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool TryRunAutoStart()
        {
            string output;
            string error;
            return RunCommand(SchtasksPath, "/run /tn \"" + TaskName + "\"", out output, out error);
        }

        private static string ExtractCommandFromTaskXml(string xml)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            int start = xml.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
            if (start < 0) return null;
            start += "<Command>".Length;
            int end = xml.IndexOf("</Command>", start, StringComparison.OrdinalIgnoreCase);
            if (end < 0) return null;

            string raw = xml.Substring(start, end - start).Trim();
            raw = raw.Replace("&amp;", "&")
                     .Replace("&lt;", "<")
                     .Replace("&gt;", ">")
                     .Replace("&quot;", "\"")
                     .Replace("&apos;", "'");
            if (raw.Length >= 2 && raw[0] == '"' && raw[raw.Length - 1] == '"')
            {
                raw = raw.Substring(1, raw.Length - 2);
            }
            return raw.Trim();
        }

        public static bool InstallAutoStart(out string error)
        {
            error = null;
            if (!PowerService.IsAdministrator())
            {
                error = "Görev Zamanlayıcı kaydı oluşturmak için Yönetici izni gerekiyor.";
                return false;
            }

            string exePath = PowerService.GetExecutablePath();
            string workDir = Path.GetDirectoryName(exePath);

            // Eski geçici isimli görevi varsa temizle
            CleanupLegacyArtifacts();

            string psScript = string.Format(
                "$ErrorActionPreference = 'Stop'; " +
                "$exe = '{0}'; " +
                "$dir = '{1}'; " +
                "$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name; " +
                "$action = New-ScheduledTaskAction -Execute $exe -Argument '--tray' -WorkingDirectory $dir; " +
                "$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user; " +
                "$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest; " +
                "$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -MultipleInstances IgnoreNew; " +
                "Register-ScheduledTask -TaskName '{2}' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null;",
                EscapePsSingle(exePath),
                EscapePsSingle(workDir),
                EscapePsSingle(TaskName));

            string output;
            if (!RunCommand(PowerShellPath, "-NoProfile -ExecutionPolicy Bypass -Command \"" + psScript + "\"", out output, out error))
            {
                return false;
            }

            if (!IsAutoStartInstalled())
            {
                error = "Görev oluşturuldu ancak doğrulamada bulunamadı.";
                return false;
            }

            CreateDesktopShortcut(exePath, workDir);
            return true;
        }

        public static bool UninstallAutoStart(out string error)
        {
            error = null;
            if (!PowerService.IsAdministrator())
            {
                error = "Görev Zamanlayıcı kaydını kaldırmak için Yönetici izni gerekiyor.";
                return false;
            }

            CleanupLegacyArtifacts();

            string output;
            bool ok = RunCommand(SchtasksPath, "/delete /tn \"" + TaskName + "\" /f", out output, out error);
            if (!ok && output != null && output.IndexOf("cannot find", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ok = true;
                error = null;
            }

            RemoveDesktopShortcut("Dizgin.lnk");
            return ok;
        }

        private static void CleanupLegacyArtifacts()
        {
            try
            {
                string outStr;
                string errStr;
                RunCommand(SchtasksPath, "/delete /tn \"" + LegacyTaskName + "\" /f", out outStr, out errStr);
                RemoveDesktopShortcut("Performans Kontrol.lnk");
            }
            catch
            {
            }
        }

        private static string EscapePsSingle(string s)
        {
            return (s ?? string.Empty).Replace("'", "''");
        }

        private static void CreateDesktopShortcut(string exePath, string workDir)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = Path.Combine(desktop, "Dizgin.lnk");

                string script = string.Format(
                    "$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('{0}'); $s.TargetPath = '{1}'; $s.WorkingDirectory = '{2}'; $s.IconLocation = '{1},0'; $s.Description = 'Dizgin — İşlemci Boost ve Güç Yönetimi'; $s.Save()",
                    EscapePsSingle(lnkPath),
                    EscapePsSingle(exePath),
                    EscapePsSingle(workDir));

                string outStr;
                string errStr;
                RunCommand(PowerShellPath, "-NoProfile -ExecutionPolicy Bypass -Command \"" + script + "\"", out outStr, out errStr);
            }
            catch
            {
            }
        }

        private static void RemoveDesktopShortcut(string fileName)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = Path.Combine(desktop, fileName);
                if (File.Exists(lnkPath))
                {
                    File.Delete(lnkPath);
                }
            }
            catch
            {
            }
        }

        private static bool RunCommand(string fileName, string args, out string output, out string error)
        {
            output = string.Empty;
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(8000);
                    output = (stdout + Environment.NewLine + stderr).Trim();
                    if (p.ExitCode != 0)
                    {
                        error = string.IsNullOrEmpty(output) ? ("Hata kodu: " + p.ExitCode) : output;
                        return false;
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
