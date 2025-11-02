using System;

namespace ScreenshotApp.Models
{
    /// <summary>
    /// Настройки приложения ScreenshotApp.
    /// </summary>
    public class AppSettings
    {
        // ✅ Новые настройки интерфейса
        public bool MinimizeToTray { get; set; } = true;
        public bool StartWithWindows { get; set; } = false;

        // ✅ Звук и язык интерфейса
        public bool PlaySoundOnCapture { get; set; } = true;
        public string Language { get; set; } = "ru-RU";

        // ✅ Горячие клавиши (пока просто как строки)
        public string HotkeyFullScreen { get; set; } = "Ctrl+Shift+PrintScreen";
        public string HotkeyActiveWindow { get; set; } = "Ctrl+Alt+PrintScreen";
        public string HotkeyRegion { get; set; } = "Shift+PrintScreen";
    }
}
