using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Collections.ObjectModel;

namespace ScreenshotApp.Views
{
    public partial class HistoryWindow : Window
    {
        public ObservableCollection<ScreenshotItem> Screenshots { get; set; }

        public HistoryWindow()
        {
            InitializeComponent();
            Screenshots = new ObservableCollection<ScreenshotItem>();
            LoadScreenshots();
            ListHistory.ItemsSource = Screenshots;
        }

        private void LoadScreenshots()
        {
            Screenshots.Clear();

            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Screenshots");
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                var info = new FileInfo(file);
                Screenshots.Add(new ScreenshotItem
                {
                    FileName = info.Name,
                    FileDate = info.LastWriteTime.ToString("dd.MM.yyyy HH:mm"),
                    FilePath = info.FullName,
                    Thumbnail = LoadThumbnail(info.FullName)
                });
            }
        }

        private BitmapImage LoadThumbnail(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path);
                bmp.DecodePixelWidth = 200;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            LoadScreenshots();
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            if (ListHistory.SelectedItem is ScreenshotItem item)
            {
                try
                {
                    System.Diagnostics.Process.Start(item.FilePath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка при открытии: {ex.Message}");
                }
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (ListHistory.SelectedItem is ScreenshotItem item)
            {
                try
                {
                    File.Delete(item.FilePath);
                    Screenshots.Remove(item);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка при удалении: {ex.Message}");
                }
            }
        }
    }

    public class ScreenshotItem
    {
        public string FileName { get; set; }
        public string FileDate { get; set; }
        public string FilePath { get; set; }
        public BitmapImage Thumbnail { get; set; }
    }
}
