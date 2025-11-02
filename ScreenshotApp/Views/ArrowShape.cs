using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ScreenshotApp.Views
{
    public class ArrowShape : Shape
    {
        public Point Start
        {
            get { return (Point)GetValue(StartProperty); }
            set { SetValue(StartProperty, value); }
        }
        public static readonly DependencyProperty StartProperty =
            DependencyProperty.Register(nameof(Start), typeof(Point), typeof(ArrowShape),
                new FrameworkPropertyMetadata(new Point(0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

        public Point End
        {
            get { return (Point)GetValue(EndProperty); }
            set { SetValue(EndProperty, value); }
        }
        public static readonly DependencyProperty EndProperty =
            DependencyProperty.Register(nameof(End), typeof(Point), typeof(ArrowShape),
                new FrameworkPropertyMetadata(new Point(0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

        public double ArrowHeadLength { get; set; } = 16;
        public double ArrowHeadAngle { get; set; } = 30;

        protected override Geometry DefiningGeometry
        {
            get
            {
                var group = new GeometryGroup();
                group.Children.Add(new LineGeometry(Start, End));

                // Вектор линии
                Vector dir = Start - End;
                if (dir.Length < 0.001) return group;
                dir.Normalize();

                // Рассчёт наконечника
                double angleRad = ArrowHeadAngle * Math.PI / 180.0;
                Vector left = new Vector(
                    dir.X * Math.Cos(angleRad) - dir.Y * Math.Sin(angleRad),
                    dir.X * Math.Sin(angleRad) + dir.Y * Math.Cos(angleRad));
                Vector right = new Vector(
                    dir.X * Math.Cos(-angleRad) - dir.Y * Math.Sin(-angleRad),
                    dir.X * Math.Sin(-angleRad) + dir.Y * Math.Cos(-angleRad));

                Point p1 = End + left * ArrowHeadLength;
                Point p2 = End + right * ArrowHeadLength;

                group.Children.Add(new LineGeometry(End, p1));
                group.Children.Add(new LineGeometry(End, p2));

                return group;
            }
        }
    }
}
