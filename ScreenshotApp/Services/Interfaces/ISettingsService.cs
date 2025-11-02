using ScreenshotApp.Models;

namespace ScreenshotApp.Services.Interfaces
{
    public interface ISettingsService
    {
        AppSettings Current { get; }
        void Load();
        void Save();
        void ResetToDefaults();
    }
}
