using System;
using System.Windows;
using System.Windows.Media;
using DependencyPropertyGenerator;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls.Shapes
{
    /// <summary>
    /// Five point star with a colored body a dark edge and a thin white rim
    /// </summary>

    // Main body brush
    [DependencyProperty<Brush>("Fill", DefaultValueExpression = "System.Windows.Media.Brushes.Gold")]
    // Inner outline
    [DependencyProperty<Brush>("InnerOutlineBrush", DefaultValueExpression = "MakeBrush(\"#E08A00\")")]
    [DependencyProperty<double>("InnerOutlineWidth", DefaultValue = 5.0)]
    // Outer outline
    [DependencyProperty<Brush>("OuterOutlineBrush", DefaultValueExpression = "System.Windows.Media.Brushes.White")]
    [DependencyProperty<double>("OuterOutlineWidth", DefaultValue = 3.0)]
    // Angle of the star in degrees
    [DependencyProperty<double>("Angle", DefaultValue = 0.0)]
    // inner point radius as a fraction of the tip radius, lower is spikier
    [DependencyProperty<double>("PointRadius", DefaultValue = 0.47)]
    // Offset to draw the drop shadow at in pixels
    [DependencyProperty<Vector>("ShadowOffset", DefaultValueExpression = "new System.Windows.Vector(0, 3)")]
    public partial class PptStar : FrameworkElement
    {
        // Always gray, 40% transparent
        private static readonly Brush ShadowBrush = MakeBrush("#303030");
        private const double ShadowOpacity = 0.4;

        public PptStar()
        {
            // rebuild on resize
            SizeChanged += (_, __) => InvalidateVisual();
        }

        // rerender if property changes
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property.OwnerType == typeof(PptStar)) InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 0 || height <= 0) return;

            // keep room for the rings so the tips dont clip
            double band = InnerOutlineWidth + OuterOutlineWidth;
            double centerX = width / 2.0;
            double centerY = height / 2.0;
            double outer = Math.Min(width, height) / 2.0 - band;
            if (outer <= 0) return;

            Geometry star = BuildStar(centerX, centerY, outer, outer * PointRadius);

            // agnle around the center
            int pushed = 0;
            if (Angle != 0)
            {
                drawingContext.PushTransform(new RotateTransform(Angle, centerX, centerY));
                pushed = 1;
            }

            // drop shadow
            if (ShadowOffset.X != 0 || ShadowOffset.Y != 0)
            {
                double shadowWidth = 2 * (InnerOutlineWidth + OuterOutlineWidth);
                Pen shadowPen = RoundPen(ShadowBrush, shadowWidth);
                drawingContext.PushOpacity(ShadowOpacity);
                drawingContext.PushTransform(new TranslateTransform(ShadowOffset.X, ShadowOffset.Y));
                drawingContext.DrawGeometry(ShadowBrush, shadowPen, star);
                drawingContext.Pop();
                drawingContext.Pop();
            }

            // render outlines and element
            double outerWidth = 2 * (InnerOutlineWidth + OuterOutlineWidth);
            double innerWidth = 2 * InnerOutlineWidth;
            if (OuterOutlineBrush != null && outerWidth > 0) drawingContext.DrawGeometry(null, RoundPen(OuterOutlineBrush, outerWidth), star);
            if (InnerOutlineBrush != null && innerWidth > 0) drawingContext.DrawGeometry(null, RoundPen(InnerOutlineBrush, innerWidth), star);
            if (Fill != null) drawingContext.DrawGeometry(Fill, null, star);

            for (int i = 0; i < pushed; i++) drawingContext.Pop();
        }

        /// <summary>
        /// Rounded pen so star tips are smooth
        /// </summary>
        private static Pen RoundPen(Brush brush, double thickness)
        {
            Pen pen = new Pen(brush, thickness);
            pen.LineJoin = PenLineJoin.Round;
            return pen;
        }

        /// <summary>
        /// Five point star path around a center
        /// </summary>
        private static Geometry BuildStar(double centerX, double centerY, double outer, double inner)
        {
            StreamGeometry geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                for (int i = 0; i < 10; i++)
                {
                    double radius = (i % 2 == 0) ? outer : inner;
                    // first point straight up
                    double angle = -Math.PI / 2.0 + i * Math.PI / 5.0;
                    Point point = new Point(centerX + radius * Math.Cos(angle), centerY + radius * Math.Sin(angle));
                    if (i == 0) context.BeginFigure(point, true, true);
                    else context.LineTo(point, true, true);
                }
            }
            geometry.Freeze();
            return geometry;
        }

        /// <summary>
        /// Solid brush from a hex color
        /// </summary>
        private static SolidColorBrush MakeBrush(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
