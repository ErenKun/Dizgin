using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PerformansKontrol
{
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Bitmap _embeddedLogo = LoadEmbeddedLogo();

        private static Bitmap LoadEmbeddedLogo()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("Dizgin.logo.png"))
                {
                    if (stream != null)
                    {
                        using (Image img = Image.FromStream(stream))
                        {
                            return new Bitmap(img);
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static ImageSource LoadHeaderLogoSource()
        {
            if (_embeddedLogo != null)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    _embeddedLogo.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    ms.Position = 0;
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            return CreateAppWindowIcon(64);
        }

        public static ImageSource CreateAppWindowIcon(int size)
        {
            using (Icon ic = CreateBaseLogoIcon(size))
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                    ic.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
        }

        public static Icon CreateModeTrayIcon(BoostModeInfo mode, int size)
        {
            System.Windows.Media.Color mc = mode != null ? mode.AccentColor : System.Windows.Media.Color.FromRgb(0, 180, 216);
            System.Drawing.Color accent = System.Drawing.Color.FromArgb(mc.R, mc.G, mc.B);

            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(System.Drawing.Color.Transparent);

                if (_embeddedLogo != null)
                {
                    g.DrawImage(_embeddedLogo, new Rectangle(0, 0, size, size));
                }
                else
                {
                    using (SolidBrush fb = new SolidBrush(accent))
                    {
                        g.FillEllipse(fb, 2, 2, size - 4, size - 4);
                    }
                }

                // Sağ alt köşeye aktif modu gösteren net durum noktası
                int dotSize = Math.Max(5, (int)Math.Round(size * 0.34));
                int ringPad = Math.Max(1, size / 16);
                int dotX = size - dotSize - 1;
                int dotY = size - dotSize - 1;

                using (SolidBrush ringBrush = new SolidBrush(System.Drawing.Color.FromArgb(24, 24, 27)))
                using (SolidBrush dotBrush = new SolidBrush(accent))
                {
                    g.FillEllipse(ringBrush, dotX - ringPad, dotY - ringPad, dotSize + ringPad * 2, dotSize + ringPad * 2);
                    g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
                }

                return BitmapToIcon(bmp);
            }
        }

        private static Icon CreateBaseLogoIcon(int size)
        {
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(System.Drawing.Color.Transparent);

                if (_embeddedLogo != null)
                {
                    g.DrawImage(_embeddedLogo, new Rectangle(0, 0, size, size));
                }
                else
                {
                    using (SolidBrush fb = new SolidBrush(System.Drawing.Color.FromArgb(0, 180, 216)))
                    {
                        g.FillEllipse(fb, 2, 2, size - 4, size - 4);
                    }
                }
                return BitmapToIcon(bmp);
            }
        }

        private static Icon BitmapToIcon(Bitmap bmp)
        {
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (Icon temp = Icon.FromHandle(hIcon))
                {
                    return (Icon)temp.Clone();
                }
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
    }
}
