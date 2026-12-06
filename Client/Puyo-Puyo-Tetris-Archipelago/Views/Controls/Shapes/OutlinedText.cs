using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DependencyPropertyGenerator;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls.Shapes
{
    /// <summary>
    /// Outlined menu text in the PPT style
    /// </summary>

    // Scale the word to fill the element
    [DependencyProperty<bool>("Scalable", DefaultValue = false)]
    // Where the scaled word sits in its box when Scalable is on
    [DependencyProperty<HorizontalAlignment>("ContentAlignment", DefaultValueExpression = "System.Windows.HorizontalAlignment.Center")]
    // The word to render
    [DependencyProperty<string>("Text", DefaultValue = "Text")]
    // Angle to tilt the whole word at
    [DependencyProperty<double>("TextRotation", DefaultValue = 0.0)]
    // Random up/down offset and tilt per letter
    [DependencyProperty<double>("LetterOffset", DefaultValue = 0.0)]
    [DependencyProperty<double>("LetterRotation", DefaultValue = 0.0)]
    // Brush to use for the text color
    [DependencyProperty<Brush>("TextBrush", DefaultValueExpression = "System.Windows.Media.Brushes.White")]
    // Inner outline color and width
    [DependencyProperty<Brush>("InnerOutlineBrush", DefaultValueExpression = "MakeBrush(\"#3A7A1E\")")]
    [DependencyProperty<double>("InnerOutlineWidth", DefaultValue = 5.0)]
    // Outer outline color and width
    [DependencyProperty<Brush>("OuterOutlineBrush")]
    [DependencyProperty<double>("OuterOutlineWidth", DefaultValue = 0.0)]
    // Drop shadow color and offset in pixels
    [DependencyProperty<Brush>("ShadowBrush", DefaultValueExpression = "MakeBrush(\"#66000000\")")]
    [DependencyProperty<Vector>("ShadowOffset", DefaultValueExpression = "new System.Windows.Vector(3, 4)")]
    // Rounded arial is close enough to the PPT font
    [DependencyProperty<FontFamily>("FontFamily", DefaultValueExpression = "Puyo_Puyo_Tetris_Archipelago.Views.AppFonts.Rounded")]
    // Font decoration forwarded to the font
    [DependencyProperty<double>("FontSize", DefaultValue = 48.0)]
    [DependencyProperty<FontWeight>("FontWeight", DefaultValueExpression = "System.Windows.FontWeights.Bold")]
    [DependencyProperty<FontStyle>("FontStyle", DefaultValueExpression = "System.Windows.FontStyles.Normal")]
    [DependencyProperty<FontStretch>("FontStretch", DefaultValueExpression = "System.Windows.FontStretches.Normal")]
    public partial class OutlinedText : FrameworkElement
    {
        // Letter geometry built once and reused until a text property changes
        private Geometry? _textGeometry;
        private Size _textSize;

        public OutlinedText()
        {
            // Trigger re-render on window size change, all defaults come from the DP metadata now
            SizeChanged += (_, __) => InvalidateVisual();
        }

        // Rerender if property changes
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property.OwnerType == typeof(OutlinedText))
            {
                // Drop the cached word so it rebuilds with the new value
                _textGeometry = null;
                InvalidateMeasure();
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            // Reuse the cached word, only rebuilt when a text property changes
            Geometry? text = EnsureText();
            if (text == null) return;
            Size naturalSize = _textSize;

            // If scalable is on, scale the text to fit the element and center it
            int transformsPushed = 0;
            if (Scalable && ActualWidth > 0 && ActualHeight > 0 && naturalSize.Width > 0 && naturalSize.Height > 0)
            {
                double scale = Math.Min(ActualWidth / naturalSize.Width, ActualHeight / naturalSize.Height);
                double scaledWidth = naturalSize.Width * scale;
                // Align the element
                double offsetX = (ActualWidth - scaledWidth) / 2.0;
                if (ContentAlignment == HorizontalAlignment.Left) offsetX = 0;
                if (ContentAlignment == HorizontalAlignment.Right) offsetX = ActualWidth - scaledWidth;
                double offsetY = (ActualHeight - naturalSize.Height * scale) / 2.0;
                drawingContext.PushTransform(new TranslateTransform(offsetX, offsetY));
                drawingContext.PushTransform(new ScaleTransform(scale, scale));
                transformsPushed = 2;
            }

            // Pens for the two outlines
            double inner = Math.Max(0, InnerOutlineWidth);
            double outer = Math.Max(0, OuterOutlineWidth);
            Pen? innerPen = null;
            if (inner > 0 && InnerOutlineBrush != null)
            {
                innerPen = new Pen(InnerOutlineBrush, 2 * inner) { LineJoin = PenLineJoin.Round };
            }

            Pen? outerPen = null;
            if (outer > 0 && OuterOutlineBrush != null)
            {
                outerPen = new Pen(OuterOutlineBrush, 2 * (inner + outer)) { LineJoin = PenLineJoin.Round };
            }

            // Draw drop shadow first
            if (ShadowBrush != null && (ShadowOffset.X != 0 || ShadowOffset.Y != 0))
            {
                Pen? shadowPen = null;
                // cover the full silhouette including the outer outline
                if (inner + outer > 0) shadowPen = new Pen(ShadowBrush, 2 * (inner + outer)) { LineJoin = PenLineJoin.Round };

                drawingContext.PushTransform(new TranslateTransform(ShadowOffset.X, ShadowOffset.Y));
                drawingContext.DrawGeometry(ShadowBrush, shadowPen, text);
                drawingContext.Pop();
            }

            // First outer outline, then inner, then text
            if (outerPen != null) drawingContext.DrawGeometry(null, outerPen, text);
            if (innerPen != null) drawingContext.DrawGeometry(null, innerPen, text);
            drawingContext.DrawGeometry(TextBrush, null, text);

            for (int i = 0; i < transformsPushed; i++) drawingContext.Pop();
        }

        /// <summary>
        /// Builds the word once and hands back the cache on every later call
        /// </summary>
        private Geometry? EnsureText()
        {
            if (_textGeometry == null) _textGeometry = BuildText(out _textSize);
            return _textGeometry;
        }

        /// <summary>
        /// Renders the letters into a geometry group, gives back the size
        /// </summary>
        private Geometry? BuildText(out Size naturalSize)
        {
            // Default values
            naturalSize = new Size(0, 0);
            if (string.IsNullOrEmpty(Text) || FontSize <= 0) return null;

            // Load font and offset ranges
            Typeface typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double maxOffset = Math.Max(0, LetterOffset);
            double maxTilt = LetterRotation;

            // Randomize using seed from the text
            Random? random = new Random(StableHash(Text));

            // Build the letters one by one
            GeometryGroup letters = new GeometryGroup();
            double cursorX = 0;

            foreach (char character in Text)
            {
                // Build single letter
                FormattedText letter = new FormattedText(
                    character.ToString(),
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    typeface, FontSize,
                    Brushes.Black,
                    pixelsPerDip
                );

                // Get offsets
                double verticalOffset = 0;
                if (maxOffset > 0) verticalOffset = (random.NextDouble() * 2 - 1) * maxOffset;
                double tilt = 0;
                if (maxTilt != 0) tilt = (random.NextDouble() * 2 - 1) * maxTilt;

                // Create actual geometry to render
                if (!char.IsWhiteSpace(character))
                {
                    Geometry glyph = letter.BuildGeometry(new Point(cursorX, verticalOffset));
                    if (tilt != 0)
                    {
                        // Rotate around the center of the letter
                        Rect box = glyph.Bounds;
                        glyph.Transform = new RotateTransform(tilt, box.X + box.Width / 2, box.Y + box.Height / 2);
                    }

                    // Add to the whole word
                    letters.Children.Add(glyph);
                }

                // Advance the cursor position
                cursorX += letter.WidthIncludingTrailingWhitespace;
            }
            if (letters.Children.Count == 0) return null;

            // Rotate the word with static rotation
            RotateTransform rotation = new RotateTransform(TextRotation);
            letters.Transform = rotation;
            Rect bounds = letters.Bounds;
            if (bounds.IsEmpty) return null;

            // Vertical box from the font line, not the ink, so tall letters don't change the height
            double top = bounds.Top;
            double height = bounds.Height;
            if (TextRotation == 0)
            {
                // Line height is the same for any letters at this size, offset letters just ride inside it
                FormattedText lineMetrics = new FormattedText("Ag", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, FontSize, Brushes.Black, pixelsPerDip);
                top = -maxOffset;
                height = lineMetrics.Height + 2 * maxOffset;
            }

            // Draw outline -> pad leaves room for both outlines
            double outline = Math.Max(0, InnerOutlineWidth);
            double pad = outline + Math.Max(0, OuterOutlineWidth);
            double shiftX = pad - bounds.Left - Math.Min(0, ShadowOffset.X);
            double shiftY = pad - top - Math.Min(0, ShadowOffset.Y);

            // Render word and shift so that word is 0,0
            TransformGroup placement = new TransformGroup();
            placement.Children.Add(rotation);
            placement.Children.Add(new TranslateTransform(shiftX, shiftY));
            letters.Transform = placement;
            letters.Freeze();

            // Leave room for both outlines
            naturalSize = new Size(
                bounds.Width + 2 * pad + Math.Abs(ShadowOffset.X),
                height + 2 * pad + Math.Abs(ShadowOffset.Y)
            );
            return letters;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            // Scalable asks for nothing so the parent stretches us, then we fit in OnRender
            if (Scalable) return new Size(0, 0);
            EnsureText();
            return _textSize;
        }

        /// <summary>
        /// Hash that stays the same across runs, since string.GetHashCode is randomized per run
        /// </summary>
        private static int StableHash(string text)
        {
            unchecked
            {
                int hash = (int)2166136261;
                foreach (char c in text) hash = (hash ^ c) * 16777619;
                return hash;
            }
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
