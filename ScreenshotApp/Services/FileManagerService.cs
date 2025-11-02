using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Serilog;
using ScreenshotApp.Models;

namespace ScreenshotApp.Services
{
    public class FileManagerService
    {
        private readonly string _defaultDir;

        public FileManagerService()
        {
            // Папка по умолчанию
            _defaultDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Screenshots");

            if (!Directory.Exists(_defaultDir))
                Directory.CreateDirectory(_defaultDir);

            // Настройка логирования
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File(Path.Combine(_defaultDir, "actions.log"), rollingInterval: RollingInterval.Day)
                .CreateLogger();
        }

        /// <summary>
        /// Сохраняет изображение — всегда спрашивает путь у пользователя.
        /// </summary>
        public string SaveImage(Bitmap image)
        {
            try
            {
                // Диалог выбора места сохранения
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "PNG Image|*.png|JPEG Image|*.jpg|Bitmap Image|*.bmp",
                    FileName = "Screenshot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")
                };

                if (dlg.ShowDialog() != true)
                    return null; // пользователь отменил

                string filePath = dlg.FileName;
                string ext = Path.GetExtension(filePath).ToLower();

                ImageFormat format = ImageFormat.Png;
                if (ext == ".jpg" || ext == ".jpeg")
                    format = ImageFormat.Jpeg;
                else if (ext == ".bmp")
                    format = ImageFormat.Bmp;

                // Сохраняем выбранный файл
                image.Save(filePath, format);
                Log.Information($"Скриншот сохранён: {filePath}");

                // ✅ Дублируем скриншот в папку Screenshots (для истории)
                try
                {
                    string historyDir = _defaultDir;
                    if (!Directory.Exists(historyDir))
                        Directory.CreateDirectory(historyDir);

                    string historyCopy = Path.Combine(historyDir, Path.GetFileName(filePath));
                    File.Copy(filePath, historyCopy, true);
                    Log.Information($"Копия добавлена в историю: {historyCopy}");
                }
                catch (Exception ex)
                {
                    Log.Warning($"Не удалось создать копию для истории: {ex.Message}");
                }

                MessageBox.Show("Изображение успешно сохранено!", "ScreenshotApp");
                return filePath;
            }
            catch (Exception ex)
            {
                Log.Error($"Ошибка при сохранении: {ex.Message}");
                MessageBox.Show("Ошибка при сохранении изображения: " + ex.Message, "ScreenshotApp");
                return null;
            }
        }

        /// <summary>
        /// Копирует изображение в буфер обмена.
        /// </summary>
        public void CopyToClipboard(Bitmap image)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    image.Save(ms, ImageFormat.Png);
                    ms.Seek(0, SeekOrigin.Begin);

                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();

                    Clipboard.SetImage(bmp);
                    Log.Information("Изображение скопировано в буфер обмена.");
                }

                MessageBox.Show("Изображение скопировано в буфер обмена!", "ScreenshotApp");
            }
            catch (Exception ex)
            {
                Log.Error($"Ошибка при копировании в буфер: {ex.Message}");
                MessageBox.Show("Ошибка при копировании изображения: " + ex.Message, "ScreenshotApp");
            }
        }
    }
}
