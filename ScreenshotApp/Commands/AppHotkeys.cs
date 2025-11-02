using System.Windows.Input;

namespace ScreenshotApp
{
    /// <summary>
    /// Единый набор шорткатов для всей программы.
    /// </summary>
    public static class AppHotkeys
    {
        // Снимок всего экрана: Ctrl + PrintScreen
        public static readonly RoutedUICommand CaptureFullScreen =
            new RoutedUICommand("Снимок всего экрана", "CaptureFullScreen", typeof(AppHotkeys),
                new InputGestureCollection { new KeyGesture(Key.Snapshot, ModifierKeys.Control) });

        // Снимок активного окна: Alt + PrintScreen
        public static readonly RoutedUICommand CaptureActiveWindow =
            new RoutedUICommand("Снимок активного окна", "CaptureActiveWindow", typeof(AppHotkeys),
                new InputGestureCollection { new KeyGesture(Key.Snapshot, ModifierKeys.Alt) });

        // Выделение области: Ctrl + Shift + S
        public static readonly RoutedUICommand CaptureRegion =
            new RoutedUICommand("Выделить область", "CaptureRegion", typeof(AppHotkeys),
                new InputGestureCollection { new KeyGesture(Key.S, ModifierKeys.Control | ModifierKeys.Shift) });

        // (опционально) Выход: Alt + F4 — обычно обрабатывает ОС, но дадим команду на всякий
        public static readonly RoutedUICommand Quit =
            new RoutedUICommand("Выход", "Quit", typeof(AppHotkeys),
                new InputGestureCollection { new KeyGesture(Key.F4, ModifierKeys.Alt) });
    }
}
