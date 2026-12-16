using System;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;

namespace PerformansKontrol
{
    internal static class Program
    {
        private const string MutexName = @"Local\Dizgin_SingleInstance_Mutex";
        private const string PipeName = "Dizgin_ShowWindow_Pipe";

        [STAThread]
        private static int Main(string[] args)
        {
            bool startMinimized = false;
            bool runSelfTest = false;
            bool waitForRestart = false;
            string pendingAction = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                    }
                    else if (string.Equals(args[i], "--verify", StringComparison.OrdinalIgnoreCase))
                    {
                        runSelfTest = true;
                    }
                    else if (string.Equals(args[i], "--wait-restart", StringComparison.OrdinalIgnoreCase))
                    {
                        waitForRestart = true;
                    }
                    else if (args[i].StartsWith("--action=", StringComparison.OrdinalIgnoreCase))
                    {
                        pendingAction = args[i].Substring("--action=".Length);
                    }
                }
            }

            if (runSelfTest)
            {
                return RunSelfVerification();
            }

            MutexSecurity mutexSec = new MutexSecurity();
            SecurityIdentifier authUsers = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
            mutexSec.AddAccessRule(new MutexAccessRule(authUsers, MutexRights.Synchronize | MutexRights.Modify, AccessControlType.Allow));

            bool createdNew;
            Mutex mutex = null;
            bool hasHandle = false;
            try
            {
                try
                {
                    mutex = new Mutex(false, MutexName, out createdNew, mutexSec);
                }
                catch (UnauthorizedAccessException)
                {
                    SignalExistingInstance();
                    return 0;
                }

                int waitMs = waitForRestart ? 4000 : 0;
                try
                {
                    hasHandle = mutex.WaitOne(waitMs, false);
                }
                catch (AbandonedMutexException)
                {
                    hasHandle = true;
                }

                if (!hasHandle)
                {
                    SignalExistingInstance();
                    return 0;
                }

                // If scheduled elevated autostart exists for this exe, delegate non-admin
                // interactive launches to it so the app opens elevated without a UAC prompt.
                if (!startMinimized && !waitForRestart && string.IsNullOrEmpty(pendingAction) &&
                    !PowerService.IsAdministrator() && TaskSchedulerService.IsAutoStartInstalledForCurrentExe())
                {
                    try { mutex.ReleaseMutex(); }
                    catch { }
                    hasHandle = false;

                    if (TaskSchedulerService.TryRunAutoStart() && SignalExistingInstanceWithRetry(3000))
                    {
                        return 0;
                    }

                    try
                    {
                        hasHandle = mutex.WaitOne(500, false);
                    }
                    catch (AbandonedMutexException)
                    {
                        hasHandle = true;
                    }
                    if (!hasHandle)
                    {
                        SignalExistingInstance();
                        return 0;
                    }
                }

                System.Windows.Forms.Application.EnableVisualStyles();
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;

                MainWindow win = new MainWindow(startMinimized, pendingAction);
                app.MainWindow = win;
                using (CancellationTokenSource cts = new CancellationTokenSource())
                {
                    StartIpcListener(win, cts.Token);
                    if (startMinimized)
                    {
                        app.Run();
                    }
                    else
                    {
                        app.Run(win);
                    }
                    cts.Cancel();
                }
            }
            finally
            {
                if (hasHandle && mutex != null)
                {
                    try { mutex.ReleaseMutex(); }
                    catch { }
                }
                if (mutex != null)
                {
                    mutex.Dispose();
                }
            }
            return 0;
        }

        private static void SignalExistingInstance()
        {
            TrySendShowSignal(1500);
        }

        private static bool SignalExistingInstanceWithRetry(int totalTimeoutMs)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < totalTimeoutMs)
            {
                if (TrySendShowSignal(150))
                {
                    return true;
                }
                Thread.Sleep(80);
            }
            return false;
        }

        private static bool TrySendShowSignal(int connectTimeoutMs)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(connectTimeoutMs);
                    byte[] payload = Encoding.UTF8.GetBytes("SHOW");
                    client.Write(payload, 0, payload.Length);
                    client.Flush();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void StartIpcListener(MainWindow window, CancellationToken token)
        {
            Thread listenerThread = new Thread(delegate()
            {
                PipeSecurity pipeSec = new PipeSecurity();
                SecurityIdentifier authUsers = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
                pipeSec.AddAccessRule(new PipeAccessRule(authUsers, PipeAccessRights.ReadWrite, AccessControlType.Allow));

                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        using (NamedPipeServerStream server = new NamedPipeServerStream(
                            PipeName,
                            PipeDirection.In,
                            1,
                            PipeTransmissionMode.Byte,
                            PipeOptions.Asynchronous,
                            128,
                            128,
                            pipeSec))
                        {
                            IAsyncResult ar = server.BeginWaitForConnection(null, null);
                            WaitHandle[] handles = new WaitHandle[] { ar.AsyncWaitHandle, token.WaitHandle };
                            int signaled = WaitHandle.WaitAny(handles);
                            if (signaled == 1 || token.IsCancellationRequested)
                            {
                                break;
                            }

                            server.EndWaitForConnection(ar);
                            byte[] buffer = new byte[32];
                            int read = server.Read(buffer, 0, buffer.Length);
                            string msg = Encoding.UTF8.GetString(buffer, 0, read);
                            if (msg.IndexOf("SHOW", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                window.Dispatcher.BeginInvoke(new Action(window.ShowFromTray));
                            }
                        }
                    }
                    catch
                    {
                        if (!token.IsCancellationRequested)
                        {
                            Thread.Sleep(250);
                        }
                    }
                }
            });
            listenerThread.IsBackground = true;
            listenerThread.Start();
        }

        private static int RunSelfVerification()
        {
            try
            {
                PowerService ps = new PowerService();
                PowerSnapshot snap = ps.GetCurrentSnapshot();
                if (string.IsNullOrEmpty(snap.SchemeGuid))
                {
                    Console.Error.WriteLine("FAIL: Could not read active power scheme: " + snap.ErrorMessage);
                    return 2;
                }

                if (BoostCatalog.Modes.Count != 7)
                {
                    Console.Error.WriteLine("FAIL: Expected 7 boost modes.");
                    return 3;
                }

                using (TelemetryService ts = new TelemetryService())
                {
                    Thread.Sleep(250);
                    CpuTelemetry t = ts.Sample();
                    Console.WriteLine("Scheme: " + snap.SchemeName + " (" + snap.SchemeGuid + ")");
                    Console.WriteLine("Boost AC=" + snap.AcBoostIndex + " DC=" + snap.DcBoostIndex);
                    Console.WriteLine("MaxProc AC=" + snap.AcMaxProcPct + "% DC=" + snap.DcMaxProcPct + "%");
                    Console.WriteLine("Attributes=" + snap.AttributesValue + " IsAdmin=" + snap.IsAdmin);
                    Console.WriteLine("Telemetry CPU=" + t.CpuUsagePercent + "% Freq=" + t.CurrentGhz + "GHz Base=" + t.BaseGhz + "GHz");
                }

                for (int i = 0; i < BoostCatalog.Modes.Count; i++)
                {
                    using (System.Drawing.Icon ic = IconFactory.CreateModeTrayIcon(BoostCatalog.Modes[i], 32))
                    {
                        if (ic == null || ic.Width != 32)
                        {
                            Console.Error.WriteLine("FAIL: Icon generation failed for index " + BoostCatalog.Modes[i].Index);
                            return 4;
                        }
                    }
                }

                MainWindow win = new MainWindow(false, null);
                UIElement content = win.Content as UIElement;
                content.Measure(new Size(504, 1200));
                content.Arrange(new Rect(0, 0, 504, content.DesiredSize.Height));
                Console.WriteLine("WPF_ContentHeight=" + Math.Round(content.DesiredSize.Height, 1));
                win.ForceCloseForExit();

                Console.WriteLine("VERIFY_OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL: " + ex);
                return 1;
            }
        }
    }
}
