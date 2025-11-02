using System;
using System.IO;
using System.Text.Json;
using ScreenshotApp.Models;

namespace ScreenshotApp.Services
{
    public class SettingsService
    {
        private readonly string _settingsFile;

        public SettingsService()
        {
            _settingsFile = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "settings.json"
            );
        }

        /// <summary>
        /// Загружает настройки (если файла нет — создаёт его по умолчанию)
        /// </summary>
        public AppSettings Load()
        {
            try
            {
                if (File.Exists(_settingsFile))
                {
                    string json = File.ReadAllText(_settingsFile);
                    return JsonSerializer.Deserialize<AppSettings>(json)
                           ?? new AppSettings();
                }

                // Если файла нет — создаём с настройками по умолчанию
                var defaultSettings = new AppSettings();
                Save(defaultSettings);
                return defaultSettings;
            }
            catch
            {
                return new AppSettings();
            }
        }

        /// <summary>
        /// Сохраняет текущие настройки в settings.json
        /// </summary>
        public void Save(AppSettings settings)
        {
            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsFile, json);
        }
    }
}
