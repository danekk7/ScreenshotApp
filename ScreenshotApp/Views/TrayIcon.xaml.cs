using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls; // <-- добавили, чтобы видеть UserControl
using Hardcodet.Wpf.TaskbarNotification;

namespace ScreenshotApp.Views
{
    public partial class TrayIcon : UserControl
    {
        public TrayIcon()
        {
            InitializeComponent();
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            var win = Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
            if (win == null)
            {
                win = new MainWindow();
                Application.Current.MainWindow = win;
            }

            win.Show();
            win.WindowState = WindowState.Normal;
            win.Activate();
        }

        private void History_Click(object sender, RoutedEventArgs e)
        {
            new HistoryWindow().ShowDialog();
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            new SettingsWindow().ShowDialog();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}
