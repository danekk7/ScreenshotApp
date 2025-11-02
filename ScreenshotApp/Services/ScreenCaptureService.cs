using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenshotApp.Views;

namespace ScreenshotApp.Services
{
    public class ScreenCaptureService
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        public Bitmap CaptureFullScreen()
        {
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            Bitmap screenshot = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(screenshot))
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
            return screenshot;
        }

        public Bitmap CaptureActiveWindow()
        {
            IntPtr handle = GetForegroundWindow();
            if (handle == IntPtr.Zero)
                throw new InvalidOperationException("Активное окно не найдено.");

            GetWindowRect(handle, out RECT rect);
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;

            Bitmap screenshot = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(screenshot))
                g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height));

            return screenshot;
        }

        public Bitmap CaptureRegionInteractive(Window parent)
        {
            RegionOverlayWindow overlay = new RegionOverlayWindow { Owner = parent };
            overlay.ShowDialog();

            if (!overlay.IsRegionSelected)
                throw new OperationCanceledException("Выделение области отменено пользователем.");

            Rectangle region = overlay.SelectedRegion;
            Bitmap bmp = new Bitmap(region.Width, region.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
                g.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size);

            return bmp;
        }

        public static BitmapImage ToBitmapImage(Bitmap bmp)
        {
            using (MemoryStream memory = new MemoryStream())
            {
                bmp.Save(memory, ImageFormat.Png);
                memory.Position = 0;
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = memory;
                image.EndInit();
                return image;
            }
        }

        public static Bitmap BitmapFromImageSource(ImageSource source)
        {
            if (source is not BitmapSource bitmapSource)
                return null;

            using (MemoryStream stream = new MemoryStream())
            {
                BitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                encoder.Save(stream);
                using (var temp = new Bitmap(stream))
                    return new Bitmap(temp);
            }
        }
    }
}
