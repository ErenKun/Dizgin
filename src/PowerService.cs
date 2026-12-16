using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PerformansKontrol
{
    public sealed class PowerService
    {
        public const string SubProcessorGuid = "54533251-82be-4824-96c1-47b60b740d00";
        public const string PerfBoostModeGuid = "be337238-0d82-4146-a960-4f3749d470c7";
        public const string ProcThrottleMaxGuid = "bc5038f7-23e0-4960-96da-33abaf5935ec";

        private const string BoostRegPath =
            @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\be337238-0d82-4146-a960-4f3749d470c7";

        private static readonly string PowerCfgPath =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "powercfg.exe");

        public static string GetExecutablePath()
        {
            Assembly asm = Assembly.GetEntryAssembly();
            if (asm != null && !string.IsNullOrEmpty(asm.Location))
            {
                return asm.Location;
            }
            return Process.GetCurrentProcess().MainModule.FileName;
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool RestartAsAdministrator(string arguments, out string error)
        {
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = GetExecutablePath();
                psi.Arguments = arguments ?? string.Empty;
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                {
                    error = "Yönetici izni kullanıcı tarafından iptal edildi.";
                }
                else
                {
                    error = "Yönetici olarak başlatılamadı: " + ex.Message;
                }
                return false;
            }
            catch (Exception ex)
            {
                error = "Yönetici olarak başlatılamadı: " + ex.Message;
                return false;
            }
        }

        public static void OpenControlPanelPowerOptions()
        {
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Path.Combine(sys, "control.exe");
            psi.Arguments = "powercfg.cpl";
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        public PowerSnapshot GetCurrentSnapshot()
        {
            PowerSnapshot snap = new PowerSnapshot();
            snap.IsAdmin = IsAdministrator();

            PowerStatus pwr = SystemInformation.PowerStatus;
            snap.IsOnAcPower = (pwr.PowerLineStatus == PowerLineStatus.Online);
            int pct = (int)Math.Round(pwr.BatteryLifePercent * 100.0);
            snap.BatteryPercent = (pct >= 0 && pct <= 100) ? pct : -1;

            string schemeGuid;
            string schemeName;
            string err;
            if (!TryGetActiveScheme(out schemeGuid, out schemeName, out err))
            {
                snap.ErrorMessage = err;
                return snap;
            }

            snap.SchemeGuid = schemeGuid;
            snap.SchemeName = schemeName;

            int acBoost;
            int dcBoost;
            if (TryQueryPowerSetting(schemeGuid, PerfBoostModeGuid, out acBoost, out dcBoost, out err))
            {
                snap.AcBoostIndex = acBoost;
                snap.DcBoostIndex = dcBoost;
            }
            else
            {
                snap.ErrorMessage = err;
            }

            int acMax;
            int dcMax;
            if (TryQueryPowerSetting(schemeGuid, ProcThrottleMaxGuid, out acMax, out dcMax, out err))
            {
                snap.AcMaxProcPct = acMax;
                snap.DcMaxProcPct = dcMax;
            }
            else
            {
                snap.AcMaxProcPct = -1;
                snap.DcMaxProcPct = -1;
            }

            snap.AttributesValue = ReadBoostAttributes();
            return snap;
        }

        public bool SetBoostMode(int? acIndex, int? dcIndex, out string error)
        {
            error = null;
            if (acIndex.HasValue && (acIndex.Value < 0 || acIndex.Value > 6))
            {
                error = "Geçersiz AC Boost değeri.";
                return false;
            }
            if (dcIndex.HasValue && (dcIndex.Value < 0 || dcIndex.Value > 6))
            {
                error = "Geçersiz DC Boost değeri.";
                return false;
            }
            if (!acIndex.HasValue && !dcIndex.HasValue)
            {
                error = "Değiştirilecek değer belirtilmedi.";
                return false;
            }

            string schemeGuid;
            string schemeName;
            if (!TryGetActiveScheme(out schemeGuid, out schemeName, out error))
            {
                return false;
            }

            if (acIndex.HasValue)
            {
                string args = string.Format(CultureInfo.InvariantCulture,
                    "/setacvalueindex {0} {1} {2} {3}",
                    schemeGuid, SubProcessorGuid, PerfBoostModeGuid, acIndex.Value);
                if (!RunPowerCfgWrite(args, out error))
                {
                    return false;
                }
            }

            if (dcIndex.HasValue)
            {
                string args = string.Format(CultureInfo.InvariantCulture,
                    "/setdcvalueindex {0} {1} {2} {3}",
                    schemeGuid, SubProcessorGuid, PerfBoostModeGuid, dcIndex.Value);
                if (!RunPowerCfgWrite(args, out error))
                {
                    return false;
                }
            }

            if (!RunPowerCfgWrite("/setactive " + schemeGuid, out error))
            {
                return false;
            }

            int verifyAc;
            int verifyDc;
            string verifyErr;
            if (TryQueryPowerSetting(schemeGuid, PerfBoostModeGuid, out verifyAc, out verifyDc, out verifyErr))
            {
                if ((acIndex.HasValue && verifyAc != acIndex.Value) ||
                    (dcIndex.HasValue && verifyDc != dcIndex.Value))
                {
                    error = "Komut çalıştı ancak Windows değeri doğrulamada farklı döndü.";
                    return false;
                }
            }

            return true;
        }

        public bool SetMaxProcessorState(int acPct, int dcPct, out string error)
        {
            error = null;
            if (acPct < 5 || acPct > 100 || dcPct < 5 || dcPct > 100)
            {
                error = "İşlemci yüzdesi 5 ile 100 arasında olmalıdır.";
                return false;
            }

            string schemeGuid;
            string schemeName;
            if (!TryGetActiveScheme(out schemeGuid, out schemeName, out error))
            {
                return false;
            }

            string argsAc = string.Format(CultureInfo.InvariantCulture,
                "/setacvalueindex {0} {1} {2} {3}",
                schemeGuid, SubProcessorGuid, ProcThrottleMaxGuid, acPct);
            if (!RunPowerCfgWrite(argsAc, out error))
            {
                return false;
            }

            string argsDc = string.Format(CultureInfo.InvariantCulture,
                "/setdcvalueindex {0} {1} {2} {3}",
                schemeGuid, SubProcessorGuid, ProcThrottleMaxGuid, dcPct);
            if (!RunPowerCfgWrite(argsDc, out error))
            {
                return false;
            }

            return RunPowerCfgWrite("/setactive " + schemeGuid, out error);
        }

        public bool EnsureVisibleInControlPanel(out string error)
        {
            error = null;
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(BoostRegPath, true))
                {
                    if (key == null)
                    {
                        error = "Güç ayarı kayıt defteri anahtarı bulunamadı.";
                        return false;
                    }
                    key.SetValue("Attributes", 2, RegistryValueKind.DWord);
                }
                return ReadBoostAttributes() == 2;
            }
            catch (UnauthorizedAccessException)
            {
                error = "Bu işlem için Yönetici (Administrator) izni gerekiyor.";
                return false;
            }
            catch (Exception ex)
            {
                error = "Kayıt defteri güncellenemedi: " + ex.Message;
                return false;
            }
        }

        public int ReadBoostAttributes()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(BoostRegPath, false))
                {
                    if (key == null)
                    {
                        return -1;
                    }
                    object val = key.GetValue("Attributes", -1);
                    return Convert.ToInt32(val, CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                return -1;
            }
        }

        private static bool TryGetActiveScheme(out string schemeGuid, out string schemeName, out string error)
        {
            schemeGuid = null;
            schemeName = null;
            string output;
            if (!RunPowerCfg("/getactivescheme", out output, out error))
            {
                return false;
            }

            Match guidMatch = Regex.Match(output, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
            if (!guidMatch.Success)
            {
                error = "Aktif güç planı GUID değeri okunamadı.";
                return false;
            }

            Guid parsed;
            if (!Guid.TryParse(guidMatch.Groups[1].Value, out parsed))
            {
                error = "Geçersiz güç planı GUID biçimi.";
                return false;
            }

            schemeGuid = parsed.ToString("D");
            Match nameMatch = Regex.Match(output, @"\(([^)]+)\)");
            schemeName = nameMatch.Success ? nameMatch.Groups[1].Value.Trim() : "Güç Planı";
            return true;
        }

        private static bool TryQueryPowerSetting(string schemeGuid, string settingGuid, out int acVal, out int dcVal, out string error)
        {
            acVal = -1;
            dcVal = -1;
            string output;
            string args = string.Format(CultureInfo.InvariantCulture,
                "/qh {0} {1} {2}", schemeGuid, SubProcessorGuid, settingGuid);

            if (!RunPowerCfg(args, out output, out error))
            {
                return false;
            }

            Match acMatch = Regex.Match(output, @"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase);
            Match dcMatch = Regex.Match(output, @"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase);

            if (!acMatch.Success || !dcMatch.Success)
            {
                MatchCollection allHex = Regex.Matches(output, @":\s*0x([0-9a-fA-F]+)\s*$", RegexOptions.Multiline);
                if (allHex.Count >= 2)
                {
                    acVal = int.Parse(allHex[allHex.Count - 2].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    dcVal = int.Parse(allHex[allHex.Count - 1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return true;
                }
                error = "Güç ayarı değerleri okunamadı.";
                return false;
            }

            acVal = int.Parse(acMatch.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            dcVal = int.Parse(dcMatch.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return true;
        }

        private static bool RunPowerCfgWrite(string args, out string error)
        {
            string output;
            if (RunPowerCfg(args, out output, out error))
            {
                return true;
            }
            if (!IsAdministrator())
            {
                error = "Bu değişiklik için Yönetici izni gerekiyor.";
            }
            return false;
        }

        private static bool RunPowerCfg(string args, out string output, out string error)
        {
            output = string.Empty;
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = PowerCfgPath;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(5000);
                    output = stdout + Environment.NewLine + stderr;

                    if (proc.ExitCode != 0)
                    {
                        string cleaned = output.Trim();
                        error = string.IsNullOrEmpty(cleaned)
                            ? string.Format(CultureInfo.InvariantCulture, "powercfg hata kodu: {0}", proc.ExitCode)
                            : cleaned;
                        return false;
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = "powercfg çalıştırılamadı: " + ex.Message;
                return false;
            }
        }
    }
}
