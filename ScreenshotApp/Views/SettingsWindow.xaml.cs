using System.Windows;
using ScreenshotApp.Models;
using ScreenshotApp.Services;

namespace ScreenshotApp.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsService _settingsService;
        private AppSettings _settings;

        public SettingsWindow()
        {
            InitializeComponent();
            _settingsService = new SettingsService();
            _settings = _settingsService.Load();

            // Подставляем значения в интерфейс
            chkMinimizeToTray.IsChecked = _settings.MinimizeToTray;
            chkStartWithWindows.IsChecked = _settings.StartWithWindows;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            _settings.MinimizeToTray = chkMinimizeToTray.IsChecked == true;
            _settings.StartWithWindows = chkStartWithWindows.IsChecked == true;

            _settingsService.Save(_settings);
            MessageBox.Show("Настройки сохранены!", "ScreenshotApp");
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
