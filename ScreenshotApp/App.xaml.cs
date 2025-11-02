using System;
using System.IO;
using System.Threading;
using System.Windows;
using Serilog;

namespace ScreenshotApp
{
    public partial class App : Application
    {
        private static Mutex _singleInstanceMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "ScreenshotApp_SingleInstance_Mutex", out createdNew);

            if (!createdNew)
            {
                MessageBox.Show("Приложение уже запущено.", "ScreenshotApp");
                Shutdown();
                return;
            }

            Directory.CreateDirectory("Logs");
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.File("Logs\\app.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            Log.Information("=== Application start ===");
            base.OnStartup(e);

            try
            {
                var mw = new MainWindow();
                Current.MainWindow = mw; // ✅ важно!
                mw.Show();
            }
            catch (Exception ex)
            {
                Log.Error("Ошибка при запуске: " + ex);
                MessageBox.Show($"Ошибка при запуске:\n{ex.Message}", "ScreenshotApp",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            try
            {
                // просто создаём, без Show() — иконка в трее будет жить самостоятельно
                _ = new Views.TrayIcon();
            }
            catch (Exception ex)
            {
                Log.Error("Ошибка при инициализации трея: " + ex);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("=== Application exit ===");
            Log.CloseAndFlush();
            _singleInstanceMutex?.ReleaseMutex();
            base.OnExit(e);
        }
    }
}
