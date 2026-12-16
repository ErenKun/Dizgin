using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PerformansKontrol
{
    public sealed class CpuTelemetry
    {
        public double CpuUsagePercent { get; set; }
        public double CurrentGhz { get; set; }
        public double BaseGhz { get; set; }
    }

    public sealed class TelemetryService : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESSOR_POWER_INFORMATION
        {
            public uint Number;
            public uint MaxMhz;
            public uint CurrentMhz;
            public uint MhzLimit;
            public uint MaxIdleState;
            public uint CurrentIdleState;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(
            out FILETIME lpIdleTime,
            out FILETIME lpKernelTime,
            out FILETIME lpUserTime);

        [DllImport("powrprof.dll", SetLastError = true)]
        private static extern int CallNtPowerInformation(
            int InformationLevel,
            IntPtr InputBuffer,
            uint InputBufferLength,
            IntPtr OutputBuffer,
            uint OutputBufferLength);

        private const int ProcessorInformationLevel = 11;

        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasPrevTimes;

        private PerformanceCounter _perfFreqCounter;
        private bool _perfCounterTried;
        private double _cachedBaseGhz;

        public TelemetryService()
        {
            _cachedBaseGhz = ReadBaseGhzFromPowerInfo();
            SampleCpuUsage();
        }

        public CpuTelemetry Sample()
        {
            CpuTelemetry t = new CpuTelemetry();
            t.CpuUsagePercent = SampleCpuUsage();
            t.BaseGhz = _cachedBaseGhz;
            t.CurrentGhz = SampleCurrentGhz();
            return t;
        }

        private double SampleCpuUsage()
        {
            FILETIME idleFt, kernelFt, userFt;
            if (!GetSystemTimes(out idleFt, out kernelFt, out userFt))
            {
                return 0.0;
            }

            ulong idle = ToUInt64(idleFt);
            ulong kernel = ToUInt64(kernelFt);
            ulong user = ToUInt64(userFt);

            if (!_hasPrevTimes)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrevTimes = true;
                return 0.0;
            }

            ulong idleDiff = idle - _prevIdle;
            ulong kernelDiff = kernel - _prevKernel;
            ulong userDiff = user - _prevUser;

            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;

            ulong total = kernelDiff + userDiff;
            if (total == 0)
            {
                return 0.0;
            }

            double busy = (double)(total - idleDiff);
            double pct = (busy / (double)total) * 100.0;
            if (pct < 0.0) pct = 0.0;
            if (pct > 100.0) pct = 100.0;
            return Math.Round(pct, 1);
        }

        private double SampleCurrentGhz()
        {
            if (!_perfCounterTried)
            {
                _perfCounterTried = true;
                try
                {
                    _perfFreqCounter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
                    _perfFreqCounter.NextValue();
                }
                catch
                {
                    if (_perfFreqCounter != null)
                    {
                        _perfFreqCounter.Dispose();
                        _perfFreqCounter = null;
                    }
                }
            }

            if (_perfFreqCounter != null && _cachedBaseGhz > 0.1)
            {
                try
                {
                    float perfPct = _perfFreqCounter.NextValue();
                    if (perfPct > 1.0f)
                    {
                        return Math.Round(_cachedBaseGhz * (perfPct / 100.0), 2);
                    }
                }
                catch
                {
                }
            }

            return ReadCurrentGhzFromPowerInfo();
        }

        private static double ReadBaseGhzFromPowerInfo()
        {
            PROCESSOR_POWER_INFORMATION[] infos = QueryProcessorPowerInfo();
            if (infos != null && infos.Length > 0 && infos[0].MaxMhz > 0)
            {
                return Math.Round(infos[0].MaxMhz / 1000.0, 2);
            }
            return 0.0;
        }

        private static double ReadCurrentGhzFromPowerInfo()
        {
            PROCESSOR_POWER_INFORMATION[] infos = QueryProcessorPowerInfo();
            if (infos == null || infos.Length == 0)
            {
                return 0.0;
            }

            double sumMhz = 0.0;
            int count = 0;
            for (int i = 0; i < infos.Length; i++)
            {
                if (infos[i].CurrentMhz > 0)
                {
                    sumMhz += infos[i].CurrentMhz;
                    count++;
                }
            }
            if (count == 0)
            {
                return 0.0;
            }
            return Math.Round((sumMhz / count) / 1000.0, 2);
        }

        private static PROCESSOR_POWER_INFORMATION[] QueryProcessorPowerInfo()
        {
            int count = Environment.ProcessorCount;
            if (count <= 0)
            {
                return null;
            }

            int structSize = Marshal.SizeOf(typeof(PROCESSOR_POWER_INFORMATION));
            int bufSize = structSize * count;
            IntPtr buffer = Marshal.AllocHGlobal(bufSize);

            try
            {
                int status = CallNtPowerInformation(
                    ProcessorInformationLevel,
                    IntPtr.Zero,
                    0,
                    buffer,
                    (uint)bufSize);

                if (status != 0)
                {
                    return null;
                }

                PROCESSOR_POWER_INFORMATION[] result = new PROCESSOR_POWER_INFORMATION[count];
                for (int i = 0; i < count; i++)
                {
                    IntPtr ptr = new IntPtr(buffer.ToInt64() + (long)(i * structSize));
                    result[i] = (PROCESSOR_POWER_INFORMATION)Marshal.PtrToStructure(
                        ptr, typeof(PROCESSOR_POWER_INFORMATION));
                }
                return result;
            }
            catch
            {
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static ulong ToUInt64(FILETIME ft)
        {
            return ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;
        }

        public void Dispose()
        {
            if (_perfFreqCounter != null)
            {
                _perfFreqCounter.Dispose();
                _perfFreqCounter = null;
            }
        }
    }
}
