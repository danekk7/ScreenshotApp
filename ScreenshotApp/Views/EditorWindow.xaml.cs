using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace ScreenshotApp.Views
{
    public partial class EditorWindow : Window
    {
        // == Инструменты ==
        private string _currentTool = "None"; // чтобы не ставить стрелку при клике в пустоту

        // == Текущее состояние ==
        private Point _startPoint;
        private Shape _currentShape;          // рисуем в данный момент (Rect/ArrowShape)
        private UIElement _selectedElement;   // выбранный (Rect/ArrowShape/TextBox)

        private bool _isDrawing;
        private bool _isDragging;             // Canvas-level drag (фигуры/стрелки/текст)
        private Point _dragStart;

        // Параметры по умолчанию
        private Brush _currentStroke = Brushes.Red;
        private double _currentThickness = 2.0;
        private Brush _currentTextBrush = Brushes.White;
        private FontFamily _currentFont = new FontFamily("Segoe UI");
        private double _currentFontSize = 20.0;

        private readonly Stack<UIElement> _undoStack = new Stack<UIElement>();
        private readonly Stack<UIElement> _redoStack = new Stack<UIElement>();

        // Adorner-слой
        private AdornerLayer _adornerLayer;
        private SelectionAdorner _selectionAdorner;

        // Зум/панорамирование
        private double _currentZoom = 1.0;
        private bool _isPanning = false;
        private Point _panStart;     // точка мыши при начале панорамирования (в координатах ScrollHost)
        private Point _panOrigin;    // offsets на момент начала панорамирования

        // Перетаскивание текста без входа в редактирование (Canvas drag)
        private TextBox _draggingText;
        private bool _textWasFocusable;

        // Прямое перетаскивание текста через его PreviewMouse* (надёжнее, чем через Canvas)
        private bool _textDirectDragging = false;
        private Point _textDirectDragStartCanvas;
        private Point _textInitialPos;

        // Размер исходного скрина (для корректной геометрии Canvas)
        private int _imageWidth;
        private int _imageHeight;

        public EditorWindow(BitmapImage image)
        {
            InitializeComponent();

            // === Фон скриншота ===
            _imageWidth = image.PixelWidth;
            _imageHeight = image.PixelHeight;

            // Canvas под размер скрина — корректная прокрутка/центрирование
            CanvasEditor.Width = _imageWidth;
            CanvasEditor.Height = _imageHeight;

            var img = new Image
            {
                Source = image,
                Stretch = Stretch.None
            };
            // Фон всегда первым ребёнком
            CanvasEditor.Children.Add(img);

            // === Автозум + центрирование ===
            Loaded += (_, __) =>
            {
                AutoFitAndCenter(image);
                _adornerLayer = AdornerLayer.GetAdornerLayer(CanvasEditor);
            };

            // === Панорамирование (MMB или Space+ЛКМ) ===
            ScrollHost.PreviewMouseDown += ScrollHost_PreviewMouseDown;
            ScrollHost.PreviewMouseMove += ScrollHost_PreviewMouseMove;
            ScrollHost.PreviewMouseUp += ScrollHost_PreviewMouseUp;
            ScrollHost.MouseLeave += ScrollHost_MouseLeave;

            // === Инспекторы по умолчанию ===
            StrokeWidthSelector.SelectedIndex = 1; // "2"

            foreach (var item in FontSizeSelector.Items)
            {
                if (item is ComboBoxItem cbi && cbi.Content.ToString() == "20")
                {
                    FontSizeSelector.SelectedItem = cbi;
                    break;
                }
            }
            FontSelector.SelectedItem = _currentFont;

            // Горячие клавиши
            this.PreviewKeyDown += EditorWindow_PreviewKeyDown;

            // ВАЖНО: отдельный обработчик двойного клика на Canvas не нужен
            // — двуклик по TextBox обрабатываем в самих PreviewMouse-хэндлерах TextBox.
        }

        // ----------------------- ЗУМ / ЦЕНТРИРОВАНИЕ -----------------------

        private void ApplyZoom(double zoom)
        {
            // Clamp для .NET Framework
            if (zoom < 0.3) zoom = 0.3;
            else if (zoom > 3.0) zoom = 3.0;

            _currentZoom = zoom;
            CanvasEditor.LayoutTransform = new ScaleTransform(_currentZoom, _currentZoom);
            CenterScrollOnCanvas();
        }

        private void CanvasEditor_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Ctrl + колесо — зум (привычно)
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                double delta = e.Delta > 0 ? 0.1 : -0.1;
                ApplyZoom(_currentZoom + delta);
                e.Handled = true;
            }
        }

        private void AutoFitAndCenter(BitmapImage image)
        {
            if (ScrollHost.ActualWidth <= 0 || ScrollHost.ActualHeight <= 0)
                return;

            double zoomX = (ScrollHost.ActualWidth - 20) / image.PixelWidth;
            double zoomY = (ScrollHost.ActualHeight - 20) / image.PixelHeight;
            double autoZoom = Math.Min(zoomX, zoomY);
            ApplyZoom(autoZoom);
            CenterScrollOnCanvas();
        }

        private void CenterScrollOnCanvas()
        {
            // Текущие размеры Canvas с учётом зума
            double w = CanvasEditor.Width * _currentZoom;
            double h = CanvasEditor.Height * _currentZoom;

            // Центрируем, если область больше viewport
            if (w > ScrollHost.ViewportWidth)
            {
                double offX = (w - ScrollHost.ViewportWidth) / 2.0;
                ScrollHost.ScrollToHorizontalOffset(offX);
            }
            else
            {
                ScrollHost.ScrollToHorizontalOffset(0);
            }

            if (h > ScrollHost.ViewportHeight)
            {
                double offY = (h - ScrollHost.ViewportHeight) / 2.0;
                ScrollHost.ScrollToVerticalOffset(offY);
            }
            else
            {
                ScrollHost.ScrollToVerticalOffset(0);
            }
        }

        // ----------------------- ПАНОРАМИРОВАНИЕ ScrollViewer -----------------------

        private bool ShouldStartPan(MouseButtonEventArgs e)
        {
            // Средняя кнопка или (Пробел + ЛКМ) — как в Photoshop
            if (e.ChangedButton == MouseButton.Middle) return true;
            if (e.ChangedButton == MouseButton.Left &&
                (Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control &&
                Keyboard.IsKeyDown(Key.Space)) return true;

            return false;
        }

        private void ScrollHost_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (ShouldStartPan(e))
            {
                _isPanning = true;
                _panStart = e.GetPosition(ScrollHost);
                _panOrigin = new Point(ScrollHost.HorizontalOffset, ScrollHost.VerticalOffset);
                ScrollHost.Cursor = Cursors.Hand;
                ScrollHost.CaptureMouse();
                e.Handled = true;
            }
        }

        private void ScrollHost_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning) return;

            var cur = e.GetPosition(ScrollHost);
            var dx = cur.X - _panStart.X;
            var dy = cur.Y - _panStart.Y;

            ScrollHost.ScrollToHorizontalOffset(_panOrigin.X - dx);
            ScrollHost.ScrollToVerticalOffset(_panOrigin.Y - dy);
        }

        private void ScrollHost_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPanning)
            {
                _isPanning = false;
                ScrollHost.ReleaseMouseCapture();
                ScrollHost.Cursor = Cursors.Arrow;
                e.Handled = true;
            }
        }

        private void ScrollHost_MouseLeave(object sender, MouseEventArgs e)
        {
            if (_isPanning)
            {
                _isPanning = false;
                ScrollHost.ReleaseMouseCapture();
                ScrollHost.Cursor = Cursors.Arrow;
            }
        }

        // ------------------------ Выбор / Инспектор ------------------------

        private void ShowAdornerFor(UIElement el)
        {
            if (_adornerLayer == null) return;

            if (_selectionAdorner != null)
            {
                _adornerLayer.Remove(_selectionAdorner);
                _selectionAdorner = null;
            }

            if (el == null || el == CanvasEditor.Children[0]) return;

            _selectionAdorner = new SelectionAdorner(el, CanvasEditor);
            _adornerLayer.Add(_selectionAdorner);
        }

        private void SelectElement(UIElement el)
        {
            _selectedElement = el;

            if (el == null)
            {
                PropertyPanel.Visibility = Visibility.Collapsed;
                if (_selectionAdorner != null) _adornerLayer?.Remove(_selectionAdorner);
                _selectionAdorner = null;
                return;
            }

            ShowAdornerFor(el);
            PropertyPanel.Visibility = Visibility.Visible;

            if (el is TextBox tb)
            {
                InspectorTitle.Text = "Свойства текста";
                TextInspector.Visibility = Visibility.Visible;
                ShapeInspector.Visibility = Visibility.Collapsed;

                _currentTextBrush = tb.Foreground;
                _currentFont = tb.FontFamily;
                _currentFontSize = tb.FontSize;

                FontSelector.SelectedItem = _currentFont;
                foreach (var item in FontSizeSelector.Items)
                {
                    if (item is ComboBoxItem cbi && cbi.Content.ToString() == ((int)_currentFontSize).ToString())
                    {
                        FontSizeSelector.SelectedItem = cbi;
                        break;
                    }
                }

                // гарантируем наличие drag-хэндлеров
                AttachTextDragHandlers(tb);
            }
            else if (el is Shape sh || el is ArrowShape)
            {
                InspectorTitle.Text = "Свойства фигуры";
                TextInspector.Visibility = Visibility.Collapsed;
                ShapeInspector.Visibility = Visibility.Visible;

                if (el is Shape s1)
                {
                    _currentStroke = s1.Stroke;
                    _currentThickness = s1.StrokeThickness;
                }
                else if (el is ArrowShape a)
                {
                    _currentStroke = a.Stroke;
                    _currentThickness = a.StrokeThickness;
                }

                foreach (var item in StrokeWidthSelector.Items)
                {
                    if (item is ComboBoxItem cbi && cbi.Content.ToString() == ((int)_currentThickness).ToString())
                    {
                        StrokeWidthSelector.SelectedItem = cbi;
                        break;
                    }
                }
            }
            else
            {
                PropertyPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void CloseInspector_Click(object sender, RoutedEventArgs e)
        {
            PropertyPanel.Visibility = Visibility.Collapsed;
            SelectElement(null);
        }

        // ------------------------ Инструменты ------------------------

        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string t)
                _currentTool = t;
        }

        // ------------------------ HitTest прямого ребёнка Canvas ------------------------

        private UIElement GetCanvasChildFromHit(DependencyObject hit)
        {
            var current = hit;
            while (current != null)
            {
                if (current is UIElement el && CanvasEditor.Children.Contains(el))
                    return el;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        // ------------------------ Мышь: рисование/перемещение ------------------------

        private void Canvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _startPoint = e.GetPosition(CanvasEditor);

            // Проверка: попали по уже существующему элементу?
            var hr = VisualTreeHelper.HitTest(CanvasEditor, _startPoint);
            if (hr != null)
            {
                var el = GetCanvasChildFromHit(hr.VisualHit);
                if (el != null && el != CanvasEditor.Children[0])
                {
                    SelectElement(el);

                    // ==== Особая логика для текста (Canvas-режим, запасной) ====
                    if (el is TextBox tb)
                    {
                        if (e.ClickCount >= 2)
                        {
                            // Двойной клик — включаем редактирование
                            tb.Focusable = true;
                            tb.Focus();
                            tb.CaretIndex = tb.Text.Length;
                            tb.SelectAll();
                            return;
                        }
                        else
                        {
                            // Одиночный клик — перетаскивание (если вдруг не сработают PreviewMouse* tb)
                            _draggingText = tb;
                            _textWasFocusable = tb.Focusable;
                            tb.Focusable = false; // чтобы не активировался курсор ввода
                        }
                    }

                    // ==== Включаем перетаскивание через Canvas ====
                    _isDragging = true;
                    _dragStart = _startPoint;
                    CanvasEditor.CaptureMouse();
                    return;
                }
            }

            // === Если инструмент фигуры — начинаем рисование ===
            if (_currentTool == "Rect")
            {
                _currentShape = new Rectangle
                {
                    Stroke = (_currentStroke as SolidColorBrush)?.Clone() ?? Brushes.Red,
                    StrokeThickness = _currentThickness
                };
                if (_currentShape.Stroke is Freezable f) f.Freeze();

                Canvas.SetLeft(_currentShape, _startPoint.X);
                Canvas.SetTop(_currentShape, _startPoint.Y);
                CanvasEditor.Children.Add(_currentShape);
                _undoStack.Push(_currentShape);
                SelectElement(_currentShape);
                _isDrawing = true;
                CanvasEditor.CaptureMouse();
            }
            else if (_currentTool == "Arrow")
            {
                _currentShape = new ArrowShape
                {
                    Stroke = (_currentStroke as SolidColorBrush)?.Clone() ?? Brushes.Red,
                    StrokeThickness = _currentThickness,
                    Start = _startPoint,
                    End = _startPoint
                };
                if (((ArrowShape)_currentShape).Stroke is Freezable f2) f2.Freeze();

                CanvasEditor.Children.Add(_currentShape);
                _undoStack.Push(_currentShape);
                SelectElement(_currentShape);
                _isDrawing = true;
                CanvasEditor.CaptureMouse();
            }
            else if (_currentTool == "Text")
            {
                var tb = CreateTextBox();
                Canvas.SetLeft(tb, _startPoint.X);
                Canvas.SetTop(tb, _startPoint.Y);
                CanvasEditor.Children.Add(tb);
                _undoStack.Push(tb);
                tb.UpdateLayout();
                ClampElementToCanvas(tb);
                SelectElement(tb);
            }
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            var pos = e.GetPosition(CanvasEditor);

            // === Перемещение выбранного элемента (Canvas-режим) ===
            if (_isDragging && _selectedElement != null &&
                (_selectionAdorner == null || !_selectionAdorner.IsDraggingHandle))
            {
                double dx = pos.X - _dragStart.X;
                double dy = pos.Y - _dragStart.Y;
                _dragStart = pos;

                if (Math.Abs(dx) < 0.01 && Math.Abs(dy) < 0.01)
                    return;

                switch (_selectedElement)
                {
                    // Стрелка (ArrowShape)
                    case ArrowShape arr:
                        arr.Start = new Point(arr.Start.X + dx, arr.Start.Y + dy);
                        arr.End = new Point(arr.End.X + dx, arr.End.Y + dy);
                        arr.InvalidateVisual();
                        break;

                    // Линия
                    case Line ln:
                        ln.X1 += dx; ln.Y1 += dy;
                        ln.X2 += dx; ln.Y2 += dy;
                        break;

                    // Текст и прямоугольник — двигаем с ограничением по Canvas
                    default:
                        double left = Canvas.GetLeft(_selectedElement); if (double.IsNaN(left)) left = 0;
                        double top = Canvas.GetTop(_selectedElement); if (double.IsNaN(top)) top = 0;

                        double newLeft = left + dx;
                        double newTop = top + dy;

                        double w = (_selectedElement as FrameworkElement)?.ActualWidth ?? 0;
                        double h = (_selectedElement as FrameworkElement)?.ActualHeight ?? 0;

                        newLeft = Math.Max(0, Math.Min(newLeft, CanvasEditor.Width - w));
                        newTop = Math.Max(0, Math.Min(newTop, CanvasEditor.Height - h));

                        Canvas.SetLeft(_selectedElement, newLeft);
                        Canvas.SetTop(_selectedElement, newTop);
                        break;
                }

                _selectionAdorner?.InvalidateArrange();
                return;
            }

            // === Рисование новых фигур ===
            if (!_isDrawing || _currentShape == null)
                return;

            if (_currentShape is Rectangle rect)
            {
                double x = Math.Min(pos.X, _startPoint.X);
                double y = Math.Min(pos.Y, _startPoint.Y);
                double w = Math.Abs(pos.X - _startPoint.X);
                double h = Math.Abs(pos.Y - _startPoint.Y);
                Canvas.SetLeft(rect, x);
                Canvas.SetTop(rect, y);
                rect.Width = w;
                rect.Height = h;
            }
            else if (_currentShape is ArrowShape arrow)
            {
                arrow.End = pos;
                arrow.InvalidateVisual();
            }
        }

        private void Canvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDrawing = false;
            _isDragging = false;
            CanvasEditor.ReleaseMouseCapture();

            // Возвращаем возможность редактировать текст
            if (_draggingText != null)
            {
                _draggingText.Focusable = _textWasFocusable;
                _draggingText = null;
            }
        }

        // ------------------------ Инспектор: фигуры ------------------------

        private void ShapeColor_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn) || !(btn.Background is SolidColorBrush rawBrush))
                return;

            _currentStroke = rawBrush;

            var target = _selectedElement ?? _selectionAdorner?.AdornedElement;
            if (target == null) return;

            var brush = rawBrush.Clone();
            brush.Freeze();

            switch (target)
            {
                case Rectangle r:
                    r.Stroke = brush;
                    break;

                case Line l:
                    l.Stroke = brush;
                    break;

                case ArrowShape a:
                    a.Stroke = brush;
                    a.InvalidateVisual();
                    break;

                case Shape s:
                    s.Stroke = brush;
                    break;
            }
        }

        private void StrokeWidthSelector_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (StrokeWidthSelector.SelectedItem is ComboBoxItem cbi &&
                double.TryParse(cbi.Content.ToString(), out var val))
            {
                _currentThickness = val;
                if (_selectedElement is Shape s) s.StrokeThickness = val;
                if (_selectedElement is ArrowShape a) { a.StrokeThickness = val; a.InvalidateVisual(); }
            }
        }

        // ------------------------ Инспектор: текст ------------------------
        private void TextColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Background is SolidColorBrush scb)
            {
                var brush = scb.Clone();
                brush.Freeze();

                _currentTextBrush = brush;
                if (_selectedElement is TextBox tb)
                {
                    tb.Foreground = brush;
                    tb.UpdateLayout();
                    ClampElementToCanvas(tb);
                    _selectionAdorner?.InvalidateArrange();
                }
            }
        }

        private void FontSelector_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_selectedElement is TextBox tb && FontSelector.SelectedItem is FontFamily ff)
            {
                _currentFont = ff;
                tb.FontFamily = ff;

                // авто‑размер и клэмп
                AutoSizeTextBox(tb);
                ClampElementToCanvas(tb);
                _selectionAdorner?.InvalidateArrange();
            }
        }

        private void FontSizeSelector_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_selectedElement is TextBox tb &&
                FontSizeSelector.SelectedItem is ComboBoxItem cbi &&
                double.TryParse(cbi.Content.ToString(), out var val))
            {
                _currentFontSize = val;
                tb.FontSize = val;

                // авто‑размер и клэмп
                AutoSizeTextBox(tb);
                ClampElementToCanvas(tb);
                _selectionAdorner?.InvalidateArrange();
            }
        }

        // ------------------------ Удаление / Команды ------------------------

        private void DeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            DeleteSelectedElement();
        }

        private void EditorWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Delete — удалить выбранный
            if (e.Key == Key.Delete && _selectedElement != null)
            {
                DeleteSelectedElement();
                e.Handled = true;
                return;
            }

            // ---- ТОЛЬКО ЭТО ДОБАВЛЕНО/ИЗМЕНЕНО: Ctrl+Shift+C = очистить холст ----
            if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) ==
                 (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
            {
                Clear_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }
            // ----------------------------------------------------------------------

            // Горячие клавиши
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Key == Key.S) { Save_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (e.Key == Key.Z) { Undo_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (e.Key == Key.Y) { Redo_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (e.Key == Key.T) { AddText_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
                if (e.Key == Key.R) { _currentTool = "Rect"; e.Handled = true; return; }
                if (e.Key == Key.A) { _currentTool = "Arrow"; e.Handled = true; return; }
            }
        }

        private void DeleteSelectedElement()
        {
            // защищаем фон (0-й элемент)
            if (_selectedElement != null && CanvasEditor.Children.Contains(_selectedElement)
                && _selectedElement != CanvasEditor.Children[0])
            {
                CanvasEditor.Children.Remove(_selectedElement);
                SelectElement(null);
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            if (CanvasEditor.Children.Count > 0 && CanvasEditor.Children[0] is Image bg)
            {
                CanvasEditor.Children.Clear();
                CanvasEditor.Children.Add(bg);
                SelectElement(null);
                _undoStack.Clear();
                _redoStack.Clear();
            }
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            if (_undoStack.Count > 0)
            {
                var last = _undoStack.Pop();
                CanvasEditor.Children.Remove(last);
                _redoStack.Push(last);
                if (_selectedElement == last) SelectElement(null);
            }
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            if (_redoStack.Count > 0)
            {
                var el = _redoStack.Pop();
                CanvasEditor.Children.Add(el);
                _undoStack.Push(el);
            }
        }

        private void AddText_Click(object sender, RoutedEventArgs e)
        {
            // Центр видимой области в координатах Canvas с учётом зума
            double viewLeftCanvas = ScrollHost.HorizontalOffset / _currentZoom;
            double viewTopCanvas = ScrollHost.VerticalOffset / _currentZoom;
            double viewCenterX = viewLeftCanvas + (ScrollHost.ViewportWidth / (2 * _currentZoom));
            double viewCenterY = viewTopCanvas + (ScrollHost.ViewportHeight / (2 * _currentZoom));

            var tb = CreateTextBox();

            // Примерная стартовая позиция с небольшим смещением
            double x = viewCenterX - 80;
            double y = viewCenterY - 10;

            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            CanvasEditor.Children.Add(tb);
            _undoStack.Push(tb);

            // Обновить размеры и ограничить в Canvas
            tb.UpdateLayout();
            AutoSizeTextBox(tb);
            ClampElementToCanvas(tb);

            SelectElement(tb);
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var rtb = new RenderTargetBitmap(
                (int)Math.Max(1, CanvasEditor.ActualWidth),
                (int)Math.Max(1, CanvasEditor.ActualHeight),
                96, 96, PixelFormats.Pbgra32);
            rtb.Render(CanvasEditor);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            var dlg = new SaveFileDialog { Filter = "PNG Image|*.png", FileName = "EditedScreenshot.png" };
            if (dlg.ShowDialog() == true)
            {
                using (var fs = File.Create(dlg.FileName)) encoder.Save(fs);
                MessageBox.Show("Изображение сохранено!", "ScreenshotApp");
            }
        }

        // ======================= КАСТОМНАЯ ФИГУРА: СТРЕЛКА =======================
        private class ArrowShape : Shape
        {
            public static readonly DependencyProperty StartProperty =
                DependencyProperty.Register(nameof(Start), typeof(Point), typeof(ArrowShape),
                    new FrameworkPropertyMetadata(new Point(0, 0), FrameworkPropertyMetadataOptions.AffectsRender));
            public static readonly DependencyProperty EndProperty =
                DependencyProperty.Register(nameof(End), typeof(Point), typeof(ArrowShape),
                    new FrameworkPropertyMetadata(new Point(0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

            public Point Start
            {
                get => (Point)GetValue(StartProperty);
                set => SetValue(StartProperty, value);
            }
            public Point End
            {
                get => (Point)GetValue(EndProperty);
                set => SetValue(EndProperty, value);
            }

            protected override Geometry DefiningGeometry
            {
                get
                {
                    var group = new GeometryGroup();
                    var line = new LineGeometry(Start, End);
                    group.Children.Add(line);

                    var dx = End.X - Start.X;
                    var dy = End.Y - Start.Y;
                    var len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 0.0001) return group;

                    var ux = dx / len;
                    var uy = dy / len;

                    var baseHead = Math.Max(10, StrokeThickness * 4);
                    var scaledHead = baseHead + Math.Min(20, len * 0.12);
                    var headLength = scaledHead;
                    var headWidth = scaledHead * 0.7;

                    var baseX = End.X - ux * headLength;
                    var baseY = End.Y - uy * headLength;

                    var nx = -uy;
                    var ny = ux;

                    var p1 = new Point(End.X, End.Y);
                    var p2 = new Point(baseX + nx * (headWidth / 2), baseY + ny * (headWidth / 2));
                    var p3 = new Point(baseX - nx * (headWidth / 2), baseY - ny * (headWidth / 2));

                    var geo = new StreamGeometry();
                    using (var ctx = geo.Open())
                    {
                        ctx.BeginFigure(p1, true, true);
                        ctx.LineTo(p2, true, true);
                        ctx.LineTo(p3, true, true);
                    }
                    geo.Freeze();

                    group.Children.Add(geo);
                    return group;
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawLine(new Pen(Stroke, StrokeThickness)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                }, Start, End);

                var dx = End.X - Start.X;
                var dy = End.Y - Start.Y;
                var len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 0.0001) return;
                var ux = dx / len;
                var uy = dy / len;

                var baseHead = Math.Max(10, StrokeThickness * 4);
                var scaledHead = baseHead + Math.Min(20, len * 0.12);
                var headLength = scaledHead;
                var headWidth = scaledHead * 0.7;

                var baseX = End.X - ux * headLength;
                var baseY = End.Y - uy * headLength;

                var nx = -uy;
                var ny = ux;

                var p1 = new Point(End.X, End.Y);
                var p2 = new Point(baseX + nx * (headWidth / 2), baseY + ny * (headWidth / 2));
                var p3 = new Point(baseX - nx * (headWidth / 2), baseY - ny * (headWidth / 2));

                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(p1, true, true);
                    ctx.LineTo(p2, true, true);
                    ctx.LineTo(p3, true, true);
                }
                geo.Freeze();

                var fill = Stroke as SolidColorBrush ?? Brushes.White;
                dc.DrawGeometry(fill, null, geo);
            }
        }

        // ======================= SelectionAdorner =======================
        private class SelectionAdorner : Adorner
        {
            private readonly UIElement _adorned;
            private readonly Canvas _canvas;
            private readonly VisualCollection _visuals;
            private readonly List<Thumb> _handles = new List<Thumb>();
            private const double HANDLE = 10;

            public bool IsDraggingHandle { get; private set; } // нужно для Canvas_MouseMove

            private bool _isMovingByFrame = false; // используется ТОЛЬКО для фигур (не для текста)
            private Point _lastMovePoint;

            public SelectionAdorner(UIElement adorned, Canvas canvas) : base(adorned)
            {
                _adorned = adorned;
                _canvas = canvas;
                _visuals = new VisualCollection(this);

                if (adorned is ArrowShape)
                {
                    var s = CreateHandle(Cursors.SizeAll);
                    var e = CreateHandle(Cursors.SizeAll);
                    s.DragDelta += (o, args) => MoveArrowEnd(true, args);
                    e.DragDelta += (o, args) => MoveArrowEnd(false, args);
                    _handles.Add(s); _handles.Add(e);
                }
                else if (adorned is Line)
                {
                    var s = CreateHandle(Cursors.SizeAll);
                    var e = CreateHandle(Cursors.SizeAll);
                    s.DragDelta += (o, args) => MoveLineEnd(true, args);
                    e.DragDelta += (o, args) => MoveLineEnd(false, args);
                    _handles.Add(s); _handles.Add(e);
                }
                else if (adorned is Rectangle)
                {
                    // 8 ручек для прямоугольника
                    for (int i = 0; i < 8; i++)
                    {
                        var h = CreateHandle(Cursors.SizeAll);
                        int index = i;
                        h.DragDelta += (o, args) => ResizeRect((Rectangle)adorned, index, args);
                        _handles.Add(h);
                    }
                }

                foreach (var h in _handles)
                {
                    h.DragStarted += (_, __) => IsDraggingHandle = true;
                    h.DragCompleted += (_, __) => IsDraggingHandle = false;
                    _visuals.Add(h);
                }

                // ВАЖНО: для текста адорнер ТОЛЬКО визуальный — не перехватывает клики,
                // чтобы прямой drag TextBox работал по PreviewMouse* самого TextBox.
                IsHitTestVisible = !(adorned is TextBox);
            }

            protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
            {
                base.OnMouseLeftButtonDown(e);
                if (IsHitTestVisible && (_adorned is Rectangle))
                {
                    _isMovingByFrame = true;
                    _lastMovePoint = e.GetPosition(_canvas);
                    CaptureMouse();
                    _canvas.Cursor = Cursors.Hand;
                    e.Handled = true;
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);

                if (!_isMovingByFrame || !(_adorned is Rectangle r))
                    return;

                var pos = e.GetPosition(_canvas);
                double dx = pos.X - _lastMovePoint.X;
                double dy = pos.Y - _lastMovePoint.Y;
                _lastMovePoint = pos;

                double left = Canvas.GetLeft(r); if (double.IsNaN(left)) left = 0;
                double top = Canvas.GetTop(r); if (double.IsNaN(top)) top = 0;

                double newLeft = left + dx;
                double newTop = top + dy;

                double w = r.ActualWidth;
                double h = r.ActualHeight;

                newLeft = Math.Max(0, Math.Min(newLeft, _canvas.Width - w));
                newTop = Math.Max(0, Math.Min(newTop, _canvas.Height - h));

                Canvas.SetLeft(r, newLeft);
                Canvas.SetTop(r, newTop);

                InvalidateArrange(); // рамка едет вместе с элементом
            }

            protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
            {
                base.OnMouseLeftButtonUp(e);
                if (_isMovingByFrame)
                {
                    _isMovingByFrame = false;
                    ReleaseMouseCapture();
                    _canvas.Cursor = Cursors.Arrow;
                    e.Handled = true;
                }
            }

            protected override void OnRender(DrawingContext dc)
            {
                if (_adorned == null) return;

                // Рамку рисуем только вокруг прямоугольника и текстового блока.
                if (_adorned is Rectangle || _adorned is TextBox)
                {
                    var bounds = new Rect(AdornedElement.RenderSize);
                    dc.DrawRectangle(
                        null,
                        new Pen(Brushes.DeepSkyBlue, 1),
                        bounds
                    );
                }
            }

            // ---- Раскладка ручек ----
            protected override Size ArrangeOverride(Size finalSize)
            {
                if (_adorned is ArrowShape arr)
                {
                    if (_handles.Count >= 2)
                    {
                        _handles[0].Arrange(new Rect(arr.Start.X - HANDLE / 2, arr.Start.Y - HANDLE / 2, HANDLE, HANDLE));
                        _handles[1].Arrange(new Rect(arr.End.X - HANDLE / 2, arr.End.Y - HANDLE / 2, HANDLE, HANDLE));
                    }
                }
                else if (_adorned is Line line)
                {
                    if (_handles.Count >= 2)
                    {
                        _handles[0].Arrange(new Rect(line.X1 - HANDLE / 2, line.Y1 - HANDLE / 2, HANDLE, HANDLE));
                        _handles[1].Arrange(new Rect(line.X2 - HANDLE / 2, line.Y2 - HANDLE / 2, HANDLE, HANDLE));
                    }
                }
                else if (_adorned is Rectangle)
                {
                    if (_handles.Count < 8) return finalSize;

                    double w = AdornedElement.RenderSize.Width;
                    double h = AdornedElement.RenderSize.Height;

                    _handles[0].Arrange(new Rect(-HANDLE / 2, -HANDLE / 2, HANDLE, HANDLE)); // TL
                    _handles[1].Arrange(new Rect(w / 2 - HANDLE / 2, -HANDLE / 2, HANDLE, HANDLE)); // TM
                    _handles[2].Arrange(new Rect(w - HANDLE / 2, -HANDLE / 2, HANDLE, HANDLE)); // TR
                    _handles[3].Arrange(new Rect(w - HANDLE / 2, h / 2 - HANDLE / 2, HANDLE, HANDLE)); // MR
                    _handles[4].Arrange(new Rect(w - HANDLE / 2, h - HANDLE / 2, HANDLE, HANDLE)); // BR
                    _handles[5].Arrange(new Rect(w / 2 - HANDLE / 2, h - HANDLE / 2, HANDLE, HANDLE)); // BM
                    _handles[6].Arrange(new Rect(-HANDLE / 2, h - HANDLE / 2, HANDLE, HANDLE)); // BL
                    _handles[7].Arrange(new Rect(-HANDLE / 2, h / 2 - HANDLE / 2, HANDLE, HANDLE)); // ML
                }

                return finalSize;
            }

            protected override int VisualChildrenCount => _visuals.Count;
            protected override Visual GetVisualChild(int index) => _visuals[index];

            private Thumb CreateHandle(Cursor cursor) =>
                new Thumb
                {
                    Width = HANDLE,
                    Height = HANDLE,
                    Background = Brushes.DeepSkyBlue,
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1),
                    Cursor = cursor
                };

            // ---- Хэндлеры для стрелки/линии/прямоугольника ----
            private void MoveArrowEnd(bool moveStart, DragDeltaEventArgs e)
            {
                if (!(_adorned is ArrowShape arr)) return;
                if (moveStart)
                    arr.Start = new Point(arr.Start.X + e.HorizontalChange, arr.Start.Y + e.VerticalChange);
                else
                    arr.End = new Point(arr.End.X + e.HorizontalChange, arr.End.Y + e.VerticalChange);
                InvalidateArrange();
                arr.InvalidateVisual();
            }

            private void MoveLineEnd(bool moveStart, DragDeltaEventArgs e)
            {
                if (!(_adorned is Line ln)) return;
                if (moveStart) { ln.X1 += e.HorizontalChange; ln.Y1 += e.VerticalChange; }
                else { ln.X2 += e.HorizontalChange; ln.Y2 += e.VerticalChange; }
                InvalidateArrange();
            }

            private void ResizeRect(Rectangle r, int idx, DragDeltaEventArgs e)
            {
                double left = Canvas.GetLeft(r); if (double.IsNaN(left)) left = 0;
                double top = Canvas.GetTop(r); if (double.IsNaN(top)) top = 0;
                double w = r.Width, h = r.Height;
                double dx = e.HorizontalChange, dy = e.VerticalChange;

                switch (idx)
                {
                    case 0: left += dx; top += dy; w -= dx; h -= dy; break; // TL
                    case 1: top += dy; h -= dy; break;                      // TM
                    case 2: top += dy; w += dx; h -= dy; break;             // TR
                    case 3: w += dx; break;                                 // MR
                    case 4: w += dx; h += dy; break;                        // BR
                    case 5: h += dy; break;                                 // BM
                    case 6: left += dx; w -= dx; h += dy; break;            // BL
                    case 7: left += dx; w -= dx; break;                     // ML
                }

                if (w < 5) w = 5;
                if (h < 5) h = 5;
                Canvas.SetLeft(r, left);
                Canvas.SetTop(r, top);
                r.Width = w; r.Height = h;
            }
        }

        // ======================= ВСПОМОГАТЕЛЬНОЕ: текст =======================

        private TextBox CreateTextBox()
        {
            var tb = new TextBox
            {
                Text = "Введите текст...",
                Foreground = _currentTextBrush,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                FontFamily = _currentFont,
                FontSize = _currentFontSize,

                // Авто‑размер: НЕ задаём Width/Height — пусть растёт вместе со шрифтом
                MinWidth = 60,
                MinHeight = 24,

                // Для одноточечного перетаскивания привычнее без переноса:
                TextWrapping = TextWrapping.NoWrap
            };

            // Хэндлеры прямого перетаскивания
            AttachTextDragHandlers(tb);

            // При фокусе — IBeam, без фокуса — “рука”
            tb.GotKeyboardFocus += (_, __) => tb.Cursor = Cursors.IBeam;
            tb.LostKeyboardFocus += (_, __) => tb.Cursor = Cursors.SizeAll;
            tb.Cursor = Cursors.SizeAll;

            return tb;
        }

        private void AttachTextDragHandlers(TextBox tb)
        {
            // снимаем на всякий
            tb.PreviewMouseLeftButtonDown -= TextBox_PreviewMouseLeftButtonDown;
            tb.PreviewMouseMove -= TextBox_PreviewMouseMove;
            tb.PreviewMouseLeftButtonUp -= TextBox_PreviewMouseLeftButtonUp;
            tb.MouseLeave -= TextBox_MouseLeave;
            tb.GotKeyboardFocus -= TextBox_GotKeyboardFocusForSelect;

            tb.PreviewMouseLeftButtonDown += TextBox_PreviewMouseLeftButtonDown;
            tb.PreviewMouseMove += TextBox_PreviewMouseMove;
            tb.PreviewMouseLeftButtonUp += TextBox_PreviewMouseLeftButtonUp;
            tb.MouseLeave += TextBox_MouseLeave;

            // чтобы при входе в редактирование выбранность не терялась
            tb.GotKeyboardFocus += TextBox_GotKeyboardFocusForSelect;
        }

        private void TextBox_GotKeyboardFocusForSelect(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox tb) SelectElement(tb);
        }

        private void TextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var tb = (TextBox)sender;

            // Двойной клик — сразу в редактирование
            if (e.ClickCount >= 2)
            {
                tb.Focusable = true;
                tb.Focus();
                tb.CaretIndex = tb.Text.Length;
                return; // не помечаем Handled — пусть TextBox получит ввод
            }

            // Выделяем элемент
            SelectElement(tb);

            // Старт прямого drag
            _textDirectDragging = true;
            _textDirectDragStartCanvas = e.GetPosition(CanvasEditor);
            double left = Canvas.GetLeft(tb); if (double.IsNaN(left)) left = 0;
            double top = Canvas.GetTop(tb); if (double.IsNaN(top)) top = 0;
            _textInitialPos = new Point(left, top);

            // Чтобы не ставился кареточный фокус во время перетаскивания
            tb.Focusable = false;
            tb.CaptureMouse();
            e.Handled = true;
        }

        private void TextBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_textDirectDragging) return;
            var tb = (TextBox)sender;

            var pos = e.GetPosition(CanvasEditor);
            double dx = pos.X - _textDirectDragStartCanvas.X;
            double dy = pos.Y - _textDirectDragStartCanvas.Y;

            double newLeft = _textInitialPos.X + dx;
            double newTop = _textInitialPos.Y + dy;

            // актуальные размеры
            tb.UpdateLayout();
            double w = tb.ActualWidth;
            double h = tb.ActualHeight;

            newLeft = Math.Max(0, Math.Min(newLeft, CanvasEditor.Width - w));
            newTop = Math.Max(0, Math.Min(newTop, CanvasEditor.Height - h));

            Canvas.SetLeft(tb, newLeft);
            Canvas.SetTop(tb, newTop);

            _selectionAdorner?.InvalidateArrange();
        }

        private void TextBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var tb = (TextBox)sender;
            if (_textDirectDragging)
            {
                _textDirectDragging = false;
                tb.ReleaseMouseCapture();
                // возвращаем возможность редактирования
                tb.Focusable = true;
                e.Handled = true;
            }
        }

        private void TextBox_MouseLeave(object sender, MouseEventArgs e)
        {
            if (_textDirectDragging && sender is TextBox tb)
            {
                _textDirectDragging = false;
                tb.ReleaseMouseCapture();
                tb.Focusable = true;
            }
        }

        private void AutoSizeTextBox(TextBox tb)
        {
            // Снимаем фиксированные размеры => авто‑размер
            tb.ClearValue(FrameworkElement.WidthProperty);
            tb.ClearValue(FrameworkElement.HeightProperty);

            // Пересчитать layout, чтобы ActualWidth/ActualHeight соответствовали новому шрифту
            tb.UpdateLayout();
        }

        private void ClampElementToCanvas(FrameworkElement el)
        {
            double left = Canvas.GetLeft(el); if (double.IsNaN(left)) left = 0;
            double top = Canvas.GetTop(el); if (double.IsNaN(top)) top = 0;

            el.UpdateLayout();
            double w = el.ActualWidth;
            double h = el.ActualHeight;

            double maxLeft = Math.Max(0, CanvasEditor.Width - w);
            double maxTop = Math.Max(0, CanvasEditor.Height - h);

            Canvas.SetLeft(el, Math.Max(0, Math.Min(left, maxLeft)));
            Canvas.SetTop(el, Math.Max(0, Math.Min(top, maxTop)));
        }
    }
}
