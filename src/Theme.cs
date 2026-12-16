using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PerformansKontrol
{
    public static class Theme
    {
        public static readonly Color BgRoot = Color.FromRgb(28, 28, 30);
        public static readonly Color BgSurface = Color.FromRgb(37, 37, 40);
        public static readonly Color BgSurfaceSubtle = Color.FromRgb(32, 32, 35);
        public static readonly Color BgSurfaceHover = Color.FromRgb(46, 46, 51);
        public static readonly Color BgPopover = Color.FromRgb(41, 41, 45);

        public static readonly Color BorderSubtle = Color.FromRgb(56, 56, 62);
        public static readonly Color BorderStrong = Color.FromRgb(74, 74, 82);

        public static readonly Color TextPrimary = Color.FromRgb(243, 243, 245);
        public static readonly Color TextSecondary = Color.FromRgb(176, 176, 184);
        public static readonly Color TextMuted = Color.FromRgb(130, 130, 140);

        public static readonly Color StatusOk = Color.FromRgb(74, 222, 128);
        public static readonly Color StatusWarn = Color.FromRgb(251, 191, 36);
        public static readonly Color StatusErr = Color.FromRgb(248, 113, 113);

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI");

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyWindows11Frame(Window window)
        {
            if (window == null) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;

                int dark = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
                }

                int cornerPref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref cornerPref, sizeof(int));
            }
            catch
            {
            }
        }

        public static Color Blend(Color baseColor, Color accentColor, double accentWeight)
        {
            double w = Math.Max(0.0, Math.Min(1.0, accentWeight));
            byte r = (byte)Math.Round(baseColor.R * (1.0 - w) + accentColor.R * w);
            byte g = (byte)Math.Round(baseColor.G * (1.0 - w) + accentColor.G * w);
            byte b = (byte)Math.Round(baseColor.B * (1.0 - w) + accentColor.B * w);
            return Color.FromRgb(r, g, b);
        }

        public static SolidColorBrush Brush(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
