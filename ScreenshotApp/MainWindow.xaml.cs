using Microsoft.Win32;
using ScreenshotApp.Services;
using ScreenshotApp.Views;
using System;
using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace ScreenshotApp
{
    public partial class MainWindow : Window
    {
        // === Routed Commands (локальные хоткеи, когда окно в фокусе) ===
        public static readonly RoutedUICommand CaptureFullCommand = new RoutedUICommand("Capture Full Screen", "CaptureFull", typeof(MainWindow));
        public static readonly RoutedUICommand CaptureWindowCommand = new RoutedUICommand("Capture Active Window", "CaptureWindow", typeof(MainWindow));
        public static readonly RoutedUICommand CaptureRegionCommand = new RoutedUICommand("Capture Region", "CaptureRegion", typeof(MainWindow));
        public static readonly RoutedUICommand EditCommand = new RoutedUICommand("Edit", "Edit", typeof(MainWindow));
        public static readonly RoutedUICommand SaveCommand = new RoutedUICommand("Save", "Save", typeof(MainWindow));
        public static readonly RoutedUICommand CopyCommand = new RoutedUICommand("Copy", "Copy", typeof(MainWindow));
        public static readonly RoutedUICommand HistoryCommand = new RoutedUICommand("History", "History", typeof(MainWindow));
        public static readonly RoutedUICommand SettingsCommand = new RoutedUICommand("Settings", "Settings", typeof(MainWindow));

        private readonly ScreenCaptureService _capture = new ScreenCaptureService();
        private readonly FileManagerService _fileManager = new FileManagerService();

        public MainWindow()
        {
            InitializeComponent();
        }

        // ========================== КНОПКИ (UI) ==========================

        private void btnFullScreen_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (Bitmap bmp = _capture.CaptureFullScreen())
                {
                    imgPreview.Source = ScreenCaptureService.ToBitmapImage(bmp);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка захвата экрана:\n" + ex.Message);
            }
        }

        private void btnWindow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (Bitmap bmp = _capture.CaptureActiveWindow())
                {
                    imgPreview.Source = ScreenCaptureService.ToBitmapImage(bmp);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка захвата активного окна:\n" + ex.Message);
            }
        }

        private void btnArea_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (Bitmap bmp = _capture.CaptureRegionInteractive(this))
                {
                    imgPreview.Source = ScreenCaptureService.ToBitmapImage(bmp);
                }
            }
            catch (OperationCanceledException)
            {
                // ESC — это не ошибка
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка захвата области:\n" + ex.Message);
            }
        }

        private void btnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (imgPreview.Source is BitmapImage bmp)
            {
                var editor = new EditorWindow(bmp);
                editor.ShowDialog();
            }
            else
            {
                MessageBox.Show("Сначала сделайте скриншот!");
            }
        }

        private void btnSaveAs_Click(object sender, RoutedEventArgs e)
        {
            if (imgPreview.Source == null)
            {
                MessageBox.Show("Сначала сделайте скриншот!");
                return;
            }

            try
            {
                Bitmap bmp = ScreenCaptureService.BitmapFromImageSource(imgPreview.Source);
                if (bmp == null)
                {
                    MessageBox.Show("Ошибка: невозможно преобразовать изображение.");
                    return;
                }

                _fileManager.SaveImage(bmp);
                bmp.Dispose();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при сохранении:\n" + ex.Message);
            }
        }

        private void btnCopy_Click(object sender, RoutedEventArgs e)
        {
            if (imgPreview.Source == null)
            {
                MessageBox.Show("Сначала сделайте скриншот!");
                return;
            }

            try
            {
                Bitmap bmp = ScreenCaptureService.BitmapFromImageSource(imgPreview.Source);
                _fileManager.CopyToClipboard(bmp);
                bmp.Dispose();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка копирования:\n" + ex.Message);
            }
        }

        private void History_Click(object sender, RoutedEventArgs e)
        {
            var win = new HistoryWindow();
            win.ShowDialog();
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            var win = new SettingsWindow();
            win.ShowDialog();
        }

        // ========================== ROUTED COMMANDS ==========================

        private void OnCaptureFullScreen(object sender, ExecutedRoutedEventArgs e) => btnFullScreen_Click(sender, e);
        private void OnCaptureActiveWindow(object sender, ExecutedRoutedEventArgs e) => btnWindow_Click(sender, e);
        private void OnCaptureRegion(object sender, ExecutedRoutedEventArgs e) => btnArea_Click(sender, e);
        private void OnEdit(object sender, ExecutedRoutedEventArgs e) => btnEdit_Click(sender, e);
        private void OnSave(object sender, ExecutedRoutedEventArgs e) => btnSaveAs_Click(sender, e);
        private void OnCopy(object sender, ExecutedRoutedEventArgs e) => btnCopy_Click(sender, e);
        private void OnHistory(object sender, ExecutedRoutedEventArgs e) => History_Click(sender, e);
        private void OnSettings(object sender, ExecutedRoutedEventArgs e) => Settings_Click(sender, e);

        // ========================== GLOBAL HOTKEYS (без PrintScreen) ==========================

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        // Цифры 1..3 (верхний ряд)
        private const int VK_1 = 0x31;
        private const int VK_2 = 0x32;
        private const int VK_3 = 0x33;

        private const int HOTKEY_ID_FULL = 0x1000;
        private const int HOTKEY_ID_WINDOW = 0x1001;
        private const int HOTKEY_ID_REGION = 0x1002;

        private HwndSource _hwndSource;
        private IntPtr _hwnd;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(WndProc);

            RegisterGlobalHotkeys();
        }

        protected override void OnClosed(EventArgs e)
        {
            try { UnregisterGlobalHotkeys(); } catch { }
            if (_hwndSource != null) { _hwndSource.RemoveHook(WndProc); _hwndSource = null; }
            base.OnClosed(e);
        }

        private void RegisterGlobalHotkeys()
        {
            // Только Ctrl+Alt+1/2/3
            RegisterHotKey(_hwnd, HOTKEY_ID_FULL, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_1); // Полный экран
            RegisterHotKey(_hwnd, HOTKEY_ID_WINDOW, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_2); // Активное окно
            RegisterHotKey(_hwnd, HOTKEY_ID_REGION, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_3); // Область
        }

        private void UnregisterGlobalHotkeys()
        {
            try { UnregisterHotKey(_hwnd, HOTKEY_ID_FULL); } catch { }
            try { UnregisterHotKey(_hwnd, HOTKEY_ID_WINDOW); } catch { }
            try { UnregisterHotKey(_hwnd, HOTKEY_ID_REGION); } catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                switch (wParam.ToInt32())
                {
                    case HOTKEY_ID_FULL:
                        try { btnFullScreen_Click(this, new RoutedEventArgs()); } catch { }
                        handled = true;
                        break;
                    case HOTKEY_ID_WINDOW:
                        try { btnWindow_Click(this, new RoutedEventArgs()); } catch { }
                        handled = true;
                        break;
                    case HOTKEY_ID_REGION:
                        try { btnArea_Click(this, new RoutedEventArgs()); } catch { }
                        handled = true;
                        break;
                }
            }
            return IntPtr.Zero;
        }
    }
}
