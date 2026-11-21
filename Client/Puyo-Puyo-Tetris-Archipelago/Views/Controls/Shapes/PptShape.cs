using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DependencyPropertyGenerator;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls.Shapes
{
    /// <summary>
    /// PPT style shape defined as four points
    /// </summary>

    // Scale the shape to fill the parent
    [DependencyProperty<bool>("Scalable", DefaultValue = false)]
    // Show the halftone dots background
    [DependencyProperty<bool>("ShowDots", DefaultValue = false)]
    // Clip the child content strictly to the four point quad so nothing spills past it
    [DependencyProperty<bool>("StrictBounds", DefaultValue = false)]
    // Points, 1 = topleft, 2 = topright, 3 = bottomright, 4 = bottomleft
    [DependencyProperty<Point>("Point1", DefaultValueExpression = "new System.Windows.Point(0, 0)")]
    [DependencyProperty<Point>("Point2", DefaultValueExpression = "new System.Windows.Point(0, 100)")]
    [DependencyProperty<Point>("Point3", DefaultValueExpression = "new System.Windows.Point(100, 100)")]
    [DependencyProperty<Point>("Point4", DefaultValueExpression = "new System.Windows.Point(100, 0)")]

    // Brush to use to fill the background
    [DependencyProperty<Brush>("Fill")]
    // Brush to use for the halftone dots if ShowDots is true
    [DependencyProperty<Brush>("DotBrush")]
    // Outline brush and width for each dot
    [DependencyProperty<Brush>("DotOutlineBrush")]
    [DependencyProperty<double>("DotOutlineThickness", DefaultValue = 0.0)]
    // Amount of pixels between the dots
    [DependencyProperty<double>("DotSpacing", DefaultValue = 16.0)]
    // Size range of the dots
    [DependencyProperty<double>("DotMinDiameter", DefaultValue = 3.0)]
    [DependencyProperty<double>("DotMaxDiameter", DefaultValue = 10.0)]
    // Angle that the dot grid is rendered at
    [DependencyProperty<double>("DotAngle", DefaultValue = 0.0)]
    // Angle at which the dots grow along
    [DependencyProperty<double>("GrowAngle", DefaultValue = 0.0)]
    // Inner outline color and width
    [DependencyProperty<Brush>("InnerOutlineBrush")]
    [DependencyProperty<double>("InnerOutlineWidth", DefaultValue = 4.0)]
    // Outer outline color and width
    [DependencyProperty<Brush>("OuterOutlineBrush")]
    [DependencyProperty<double>("OuterOutlineWidth", DefaultValue = 6.0)]
    // Offset to draw the drop shadow at in pixels
    [DependencyProperty<Vector>("ShadowOffset", DefaultValueExpression = "new System.Windows.Vector(7, 9)")]
    public partial class PptShape : Decorator
    {
        // Always gray, 40% transparent
        private static readonly Brush ShadowBrush = MakeBrush("#303030");
        private const double ShadowOpacity = 0.4;

        // Bitmap rendered on non-UI thread so that main thread doesn't freeze
        private RenderTargetBitmap? _dotBitmap;
        // Bitmap size cached so we don't rerender if not needed
        private Size _dotBitmapSize;
        // Is it rendering right now
        private bool _dotRenderPending;

        public PptShape()
        {
            // if size of element changes, rerender
            SizeChanged += (_, __) => InvalidateVisual();
        }

        // Rerender if property changes
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property.OwnerType == typeof(PptShape))
            {
                // Clear cache so rerenders
                _dotBitmap = null;
                InvalidateMeasure();
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            // Scale corners if Scalable is true
            Size size = new Size(ActualWidth, ActualHeight);
            Point corner1 = ScaleCorner(Point1, size);
            Point corner2 = ScaleCorner(Point2, size);
            Point corner3 = ScaleCorner(Point3, size);
            Point corner4 = ScaleCorner(Point4, size);

            // Build the quad from the four corners
            StreamGeometry quad = new StreamGeometry();
            using (StreamGeometryContext ctx = quad.Open())
            {
                ctx.BeginFigure(corner1, true, true);
                ctx.LineTo(corner2, true, false);
                ctx.LineTo(corner3, true, false);
                ctx.LineTo(corner4, true, false);
            }
            quad.Freeze();

            // Render drop shadow first
            if (ShadowOffset.X != 0 || ShadowOffset.Y != 0)
            {
                // Set shadow pen to the size of both outline widths so the shadow grows
                double reach = InnerOutlineWidth + OuterOutlineWidth;
                Pen? shadowPen = null;
                if (reach > 0) shadowPen = new Pen(ShadowBrush, 2 * reach) { LineJoin = PenLineJoin.Miter, MiterLimit = 10 };
                // Draw shadow as solid shape with opacity to prevent drawing over itself multiple times
                drawingContext.PushOpacity(ShadowOpacity);
                drawingContext.PushTransform(new TranslateTransform(ShadowOffset.X, ShadowOffset.Y));
                drawingContext.DrawGeometry(ShadowBrush, shadowPen, quad);
                drawingContext.Pop();
                drawingContext.Pop();
            }

            // Draw outlines, outer first, inner after
            DrawOutline(drawingContext, quad, OuterOutlineBrush, 2 * (InnerOutlineWidth + OuterOutlineWidth));
            DrawOutline(drawingContext, quad, InnerOutlineBrush, 2 * InnerOutlineWidth);

            // Draw the gradient background
            if (Fill != null) drawingContext.DrawGeometry(Fill, null, quad);

            // Draw the dots, painted into the quad so that they can never bleed past it
            if (ShowDots && DotBrush != null)
            {
                // Scale the dots with the shape so the halftone looks the same at any resolution
                double dotScale = ContentScale(size);
                DrawDotsCached(drawingContext, quad, corner1, corner2, corner3, corner4, size, dotScale);
            }
        }

        /// <summary>
        /// Draws one outline around the quad
        /// </summary>
        private static void DrawOutline(DrawingContext drawingContext, Geometry geometry, Brush? brush, double thickness)
        {
            if (brush == null || thickness <= 0) return;
            drawingContext.DrawGeometry(null, new Pen(brush, thickness), geometry);
        }

        /// <summary>
        /// Draws the dots from a rendered bitmap, stretching it while resizing so they stay visible without rerendering
        /// </summary>
        private void DrawDotsCached(DrawingContext drawingContext, Geometry quad, Point corner1, Point corner2, Point corner3, Point corner4, Size size, double scale)
        {
            // Run background thread render
            RequestDotRender(corner1, corner2, corner3, corner4, size, scale);
            if (_dotBitmap == null) return;

            // Paint the rendered dots across the element rect and clamp so it never goes outside of the parent
            ImageBrush dots = new ImageBrush(_dotBitmap)
            {
                Stretch = Stretch.Fill,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, size.Width, size.Height)
            };
            dots.Freeze();
            drawingContext.DrawGeometry(dots, null, quad);
        }

        /// <summary>
        /// Kicks off a background render of the dots at the current size if one is needed and none is running
        /// </summary>
        private void RequestDotRender(Point corner1, Point corner2, Point corner3, Point corner4, Size size, double scale)
        {
            if (size.Width <= 0 || size.Height <= 0) return;

            // One render at a time
            if (_dotRenderPending) return;
            bool sizeMatches = _dotBitmap != null && Math.Abs(size.Width - _dotBitmapSize.Width) < 0.5 && Math.Abs(size.Height - _dotBitmapSize.Height) < 0.5;
            if (sizeMatches) return;

            // Build the halftone geometry at this size
            BuildDots(corner1, corner2, corner3, corner4, scale, out GeometryGroup? outlineDots, out GeometryGroup? fillDots);

            // Draw the dots into a drawing then freeze it so the worker can rasterize it off thread
            DrawingGroup content = new DrawingGroup();
            using (DrawingContext context = content.Open())
            {
                if (outlineDots != null) context.DrawGeometry(FrozenCopy(DotOutlineBrush), null, outlineDots);
                if (fillDots != null) context.DrawGeometry(FrozenCopy(DotBrush), null, fillDots);
            }
            content.Freeze();

            // Render at device pixels so the dots stay sharp on high dpi screens
            double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            int pixelWidth = Math.Max(1, (int)Math.Ceiling(size.Width * dpiScale));
            int pixelHeight = Math.Max(1, (int)Math.Ceiling(size.Height * dpiScale));
            Size target = size;

            _dotRenderPending = true;
            AsyncRenderer.Render(content, pixelWidth, pixelHeight, 96.0 * dpiScale, rendered =>
            {
                // Back on the UI thread, adopt the fresh bitmap and repaint
                _dotRenderPending = false;
                _dotBitmap = rendered;
                _dotBitmapSize = target;
                InvalidateVisual();
            });
        }

        /// <summary>
        /// Returns a frozen copy of a brush so it can cross to the worker thread
        /// </summary>
        private static Brush? FrozenCopy(Brush? brush)
        {
            if (brush == null) return null;
            if (brush.IsFrozen) return brush;
            Brush copy = brush.Clone();
            if (copy.CanFreeze) copy.Freeze();
            return copy;
        }

        /// <summary>
        /// Builds the halftone dots into frozen outline and fill geometries
        /// </summary>
        private void BuildDots(Point corner1, Point corner2, Point corner3, Point corner4, double scale, out GeometryGroup? outlineDots, out GeometryGroup? fillDots)
        {
            // Box around the quad, so the dots fill and grow across the shape, not the parent
            double minX = Math.Min(Math.Min(corner1.X, corner2.X), Math.Min(corner3.X, corner4.X));
            double maxX = Math.Max(Math.Max(corner1.X, corner2.X), Math.Max(corner3.X, corner4.X));
            double minY = Math.Min(Math.Min(corner1.Y, corner2.Y), Math.Min(corner3.Y, corner4.Y));
            double maxY = Math.Max(Math.Max(corner1.Y, corner2.Y), Math.Max(corner3.Y, corner4.Y));
            double boxWidth = maxX - minX;
            double boxHeight = maxY - minY;
            outlineDots = null;
            fillDots = null;
            if (boxWidth <= 0 || boxHeight <= 0) return;

            // Negative spacing would break, then scale it with the shape
            double spacing = DotSpacing;
            if (DotSpacing <= 0) spacing = 16.0;
            spacing *= scale;

            // Dot angle in cosine and sine
            double dotsAngle = DotAngle * Math.PI / 180.0;
            double dotsCos = Math.Cos(dotsAngle);
            double dotsSin = Math.Sin(dotsAngle);

            // Amount of pixels moved X and Y for column and row in pixels
            double columnStepX = dotsCos * spacing;
            double columnStepY = dotsSin * spacing;
            double rowStepX = -dotsSin * spacing;
            double rowStepY = dotsCos * spacing;

            // Grow angle
            double growAngle = GrowAngle * Math.PI / 180.0;
            double growCos = Math.Cos(growAngle);
            double growSin = Math.Sin(growAngle);

            // The four corners on the grow axis
            double cornerA = minX * growCos + minY * growSin;
            double cornerB = maxX * growCos + minY * growSin;
            double cornerC = minX * growCos + maxY * growSin;
            double cornerD = maxX * growCos + maxY * growSin;

            // Size range
            double minSize = Math.Min(Math.Min(cornerA, cornerB), Math.Min(cornerC, cornerD));
            double maxSize = Math.Max(Math.Max(cornerA, cornerB), Math.Max(cornerC, cornerD));
            double sizeRange = Math.Max(1e-6, maxSize - minSize);

            double minRadius = DotMinDiameter / 2.0 * scale;
            double maxRadius = DotMaxDiameter / 2.0 * scale;

            // Scale outline
            double maxOutline = 0.0;
            bool drawOutline = DotOutlineBrush != null && DotOutlineThickness > 0;
            if (drawOutline) maxOutline = DotOutlineThickness * scale;
            double margin = Math.Max(minRadius, maxRadius) + maxOutline + 1.0;

            // Walk out from the center far enough to cover the whole box, even at odd angles
            double centerX = (minX + maxX) / 2.0;
            double centerY = (minY + maxY) / 2.0;
            double coverRadius = 0.5 * Math.Sqrt(boxWidth * boxWidth + boxHeight * boxHeight) + spacing;
            int steps = (int)Math.Ceiling(coverRadius / spacing) + 1;

            // First render outline, then dots
            if (drawOutline) outlineDots = new GeometryGroup() { FillRule = FillRule.Nonzero };
            fillDots = new GeometryGroup() { FillRule = FillRule.Nonzero };
            for (int row = -steps; row <= steps; row++)
            {
                // Offset every other row for the staggered look
                double staggeredColumn = 0.0;
                if ((row & 1) != 0) staggeredColumn = 0.5;
                for (int column = -steps; column <= steps; column++)
                {
                    double columnIndex = column + staggeredColumn;
                    double x = centerX + columnIndex * columnStepX + row * rowStepX;
                    double y = centerY + columnIndex * columnStepY + row * rowStepY;

                    // Skip dots outside the box, with a dot of margin for partial ones
                    if (x < minX - margin || x > maxX + margin || y < minY - margin || y > maxY + margin) continue;

                    // Position -> size
                    double growT = Math.Clamp(((x * growCos + y * growSin) - minSize) / sizeRange, 0, 1);
                    double radius = minRadius + (maxRadius - minRadius) * growT;
                    Point center = new Point(x, y);

                    // Outline disc grows down with the dot, full thickness at the biggest diameter
                    if (drawOutline)
                    {
                        double outline = maxOutline * (radius / maxRadius);
                        outlineDots!.Children.Add(new EllipseGeometry(center, radius + outline, radius + outline));
                    }
                    fillDots.Children.Add(new EllipseGeometry(center, radius, radius));
                }
            }

            // Freeze for the render thread
            outlineDots?.Freeze();
            fillDots.Freeze();
        }

        /// <summary>
        /// The quad's raw size from its points
        /// </summary>
        private Size QuadExtent()
        {
            double maxX = Math.Max(Math.Max(Point1.X, Point2.X), Math.Max(Point3.X, Point4.X));
            double maxY = Math.Max(Math.Max(Point1.Y, Point2.Y), Math.Max(Point3.Y, Point4.Y));
            return new Size(maxX, maxY);
        }

        /// <summary>
        /// The size we want to be including outlines and shadow, only used when scalable is false
        /// </summary>
        private Size DesignSize()
        {
            Size quad = QuadExtent();
            double band = InnerOutlineWidth + OuterOutlineWidth;
            return new Size(
                quad.Width + band + Math.Max(0, ShadowOffset.X),
                quad.Height + band + Math.Max(0, ShadowOffset.Y)
            );
        }

        /// <summary>
        /// Maps a corner into the render size, stretched to fill when Scalable
        /// </summary>
        private Point ScaleCorner(Point corner, Size size)
        {
            double scaleX = 1.0;
            double scaleY = 1.0;
            if (Scalable && size.Width > 0 && size.Height > 0)
            {
                Size extent = QuadExtent();
                if (extent.Width > 0 && extent.Height > 0)
                {
                    scaleX = size.Width / extent.Width;
                    scaleY = size.Height / extent.Height;
                }
            }
            return new Point(corner.X * scaleX, corner.Y * scaleY);
        }

        /// <summary>
        /// How much the quad got scaled up, 1 when not Scalable
        /// </summary>
        private double ContentScale(Size size)
        {
            if (!Scalable || size.Width <= 0 || size.Height <= 0) return 1.0;
            Size extent = QuadExtent();
            if (extent.Width <= 0 || extent.Height <= 0) return 1.0;

            // Average the two axes so round dots stay round
            double scaleX = size.Width / extent.Width;
            double scaleY = size.Height / extent.Height;
            return Math.Sqrt(scaleX * scaleY);
        }

        /// <summary>
        /// The upright box sitting at the midpoint of the (scaled) quad's slant, where the child is put
        /// </summary>
        private Rect QuadBounds(Size size)
        {
            Point topLeft = ScaleCorner(Point1, size);
            Point topRight = ScaleCorner(Point2, size);
            Point bottomRight = ScaleCorner(Point3, size);
            Point bottomLeft = ScaleCorner(Point4, size);

            // Put each edge halfway along the slant between its two corners
            double left = (topLeft.X + bottomLeft.X) / 2;
            double right = (topRight.X + bottomRight.X) / 2;
            double top = (topLeft.Y + topRight.Y) / 2;
            double bottom = (bottomLeft.Y + bottomRight.Y) / 2;
            return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }


        protected override Size MeasureOverride(Size availableSize)
        {
            // Measure the child but don't let it affect our size due to shape
            Child?.Measure(availableSize);
            if (Scalable) return new Size(0, 0);
            return DesignSize();
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            // Strict fits the child inside the four points, loose centers it on the slant midpoints
            Rect bounds = StrictBounds ? StrictQuadBounds(arrangeSize) : QuadBounds(arrangeSize);
            Child?.Arrange(bounds);

            // Strict also clips the child to the quad as a backstop, loose leaves it free to spill
            if (Child != null) Child.Clip = StrictBounds ? ChildClip(arrangeSize, bounds) : null;
            return arrangeSize;
        }

        /// <summary>
        /// The largest upright box that still sits fully inside the four point quad
        /// </summary>
        private Rect StrictQuadBounds(Size size)
        {
            Point topLeft = ScaleCorner(Point1, size);
            Point topRight = ScaleCorner(Point2, size);
            Point bottomRight = ScaleCorner(Point3, size);
            Point bottomLeft = ScaleCorner(Point4, size);

            // Pull each edge in to the innermost of its two corners so the box never crosses a slant
            double left = Math.Max(topLeft.X, bottomLeft.X);
            double right = Math.Min(topRight.X, bottomRight.X);
            double top = Math.Max(topLeft.Y, topRight.Y);
            double bottom = Math.Min(bottomLeft.Y, bottomRight.Y);
            return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        /// <summary>
        /// The four point quad shifted into the child's own coordinate space
        /// </summary>
        private Geometry ChildClip(Size size, Rect bounds)
        {
            Point c1 = ScaleCorner(Point1, size);
            Point c2 = ScaleCorner(Point2, size);
            Point c3 = ScaleCorner(Point3, size);
            Point c4 = ScaleCorner(Point4, size);

            // Offset
            double ox = bounds.X;
            double oy = bounds.Y;
            StreamGeometry quad = new StreamGeometry();
            using (StreamGeometryContext ctx = quad.Open())
            {
                ctx.BeginFigure(new Point(c1.X - ox, c1.Y - oy), true, true);
                ctx.LineTo(new Point(c2.X - ox, c2.Y - oy), true, false);
                ctx.LineTo(new Point(c3.X - ox, c3.Y - oy), true, false);
                ctx.LineTo(new Point(c4.X - ox, c4.Y - oy), true, false);
            }
            quad.Freeze();
            return quad;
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

        /// <summary>
        /// Top to bottom gradient from two hex colors
        /// </summary>
        private static LinearGradientBrush MakeGradient(string topHex, string bottomHex)
        {
            LinearGradientBrush brush = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString(topHex),
                (Color)ColorConverter.ConvertFromString(bottomHex),
                new Point(0, 0),
                new Point(0, 1)
            );
            brush.Freeze();
            return brush;
        }
    }
}
