using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;

namespace ScreenshotApp.Views
{
    public partial class RegionOverlayWindow : Window
    {
        private Point _start;
        private Point _end;
        private Rectangle _selection;
        private bool _isSelecting;
        private Canvas _canvas;

        public bool IsRegionSelected { get; private set; }
        public System.Drawing.Rectangle SelectedRegion { get; private set; }

        public RegionOverlayWindow()
        {
            InitializeComponent();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(50, 0, 0, 0));
            WindowState = WindowState.Maximized;
            Topmost = true;
            Cursor = Cursors.Cross;

            // создаем Canvas как основное содержимое окна
            _canvas = new Canvas();
            Content = _canvas;

            // создаем прямоугольник выделения
            _selection = new Rectangle
            {
                Stroke = Brushes.DeepSkyBlue,
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(60, 0, 120, 215)),
                Visibility = Visibility.Collapsed
            };
            _canvas.Children.Add(_selection);

            MouseDown += Window_MouseDown;
            MouseMove += Window_MouseMove;
            MouseUp += Window_MouseUp;
            KeyDown += Window_KeyDown;
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _start = e.GetPosition(this);
                _selection.Visibility = Visibility.Visible;
                _isSelecting = true;
            }
        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isSelecting)
            {
                _end = e.GetPosition(this);

                double x = Math.Min(_start.X, _end.X);
                double y = Math.Min(_start.Y, _end.Y);
                double w = Math.Abs(_start.X - _end.X);
                double h = Math.Abs(_start.Y - _end.Y);

                Canvas.SetLeft(_selection, x);
                Canvas.SetTop(_selection, y);
                _selection.Width = w;
                _selection.Height = h;
            }
        }

        private void Window_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isSelecting)
            {
                _isSelecting = false;
                this.Hide();

                double x = Math.Min(_start.X, _end.X);
                double y = Math.Min(_start.Y, _end.Y);
                double w = Math.Abs(_start.X - _end.X);
                double h = Math.Abs(_start.Y - _end.Y);

                SelectedRegion = new System.Drawing.Rectangle((int)x, (int)y, (int)w, (int)h);
                IsRegionSelected = true;

                if (this.IsLoaded && this.IsVisible)
                {
                    DialogResult = true;
                }
                Close();
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                IsRegionSelected = false;
                if (this.IsLoaded && this.IsVisible)
                {
                    DialogResult = false;
                }
                Close();
            }
        }
    }
}
