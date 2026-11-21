using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls
{
    /// <summary>
    /// Shared letter measuring so the selection and cursor match the overlay
    /// </summary>
    internal static class OverlayMetrics
    {
        // Same font the overlay draws
        internal static readonly FontFamily Font = new FontFamily("Arial Rounded MT Bold, Segoe UI, Arial");
        // Same culture the overlay measures in
        private static readonly CultureInfo Culture = CultureInfo.CurrentUICulture;

        /// <summary>
        /// Typeface at the overlay weight
        /// </summary>
        internal static Typeface Face(FontWeight weight)
        {
            return new Typeface(Font, FontStyles.Normal, weight, FontStretches.Normal);
        }

        /// <summary>
        /// Running x for each character index
        /// </summary>
        internal static double[] Advances(string text, Typeface typeface, double fontSize, double pixelsPerDip, out double total)
        {
            double[] cumulative = new double[text.Length + 1];
            double x = 0;
            cumulative[0] = 0;
            for (int i = 0; i < text.Length; i++)
            {
                FormattedText letter = new FormattedText(
                    text[i].ToString(),
                    Culture,
                    FlowDirection.LeftToRight,
                    typeface, fontSize,
                    Brushes.Black,
                    pixelsPerDip
                );
                x += letter.WidthIncludingTrailingWhitespace;
                cumulative[i + 1] = x;
            }
            total = x;
            return cumulative;
        }

        /// <summary>
        /// Steady line height for any value
        /// </summary>
        internal static double LineHeight(Typeface typeface, double fontSize, double pixelsPerDip)
        {
            FormattedText probe = new FormattedText(
                "Ag",
                Culture,
                FlowDirection.LeftToRight,
                typeface, fontSize,
                Brushes.Black,
                pixelsPerDip
            );
            return probe.Height;
        }

        /// <summary>
        /// Selection and cursor height past the outline
        /// </summary>
        internal static double SelectionHeight(Typeface typeface, double fontSize, double pixelsPerDip, double outline)
        {
            return LineHeight(typeface, fontSize, pixelsPerDip) + 2.0 * (outline + 1.0);
        }

        /// <summary>
        /// Left edge of the centered word
        /// </summary>
        internal static double WordLeft(double actualWidth, double total)
        {
            return (actualWidth - total) / 2.0;
        }
    }

    /// <summary>
    /// Draws the selection behind the letters
    /// </summary>
    internal sealed class TextSelectionHighlight : FrameworkElement
    {
        // The value being drawn
        private string _text = string.Empty;
        // Selected run from the text box
        private int _selectionStart;
        private int _selectionLength;
        // Size and weight match the overlay
        private double _fontSize = 18.0;
        private FontWeight _weight = FontWeights.Bold;
        // Selection color
        private Brush? _highlight;
        // Letter outline width the selection grows past
        private double _outline = 2.0;
        // Rounding on the selection corners
        private double _cornerRadius = 4.0;

        /// <summary>The selected value</summary>
        public string Text
        {
            get => _text;
            set { _text = value ?? string.Empty; InvalidateVisual(); }
        }

        /// <summary>First selected character index</summary>
        public int SelectionStart
        {
            get => _selectionStart;
            set { _selectionStart = value; InvalidateVisual(); }
        }

        /// <summary>How many characters are selected</summary>
        public int SelectionLength
        {
            get => _selectionLength;
            set { _selectionLength = value; InvalidateVisual(); }
        }

        /// <summary>Letter size kept equal to the overlay</summary>
        public double FontSize
        {
            get => _fontSize;
            set { _fontSize = value; InvalidateVisual(); }
        }

        /// <summary>Letter weight kept equal to the overlay</summary>
        public FontWeight Weight
        {
            get => _weight;
            set { _weight = value; InvalidateVisual(); }
        }

        /// <summary>Selection fill color</summary>
        public Brush? Highlight
        {
            get => _highlight;
            set { _highlight = value; InvalidateVisual(); }
        }

        /// <summary>Letter outline width the selection pads past</summary>
        public double Outline
        {
            get => _outline;
            set { _outline = value; InvalidateVisual(); }
        }

        /// <summary>Corner rounding on the selection</summary>
        public double CornerRadius
        {
            get => _cornerRadius;
            set { _cornerRadius = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            // Nothing to draw without all three
            if (string.IsNullOrEmpty(_text) || _selectionLength <= 0 || _highlight == null) return;
            if (_fontSize <= 0) return;

            // Clamp the selected run to the text
            int start = Math.Clamp(_selectionStart, 0, _text.Length);
            int end = Math.Clamp(_selectionStart + _selectionLength, 0, _text.Length);
            if (end <= start) return;

            Typeface typeface = OverlayMetrics.Face(_weight);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            double total;
            double[] advances = OverlayMetrics.Advances(_text, typeface, _fontSize, pixelsPerDip, out total);

            double wordLeft = OverlayMetrics.WordLeft(ActualWidth, total);
            double selectionLeft = wordLeft + advances[start];
            double selectionRight = wordLeft + advances[end];

            // Grow past the letter outline
            double padX = _outline + 1.0;
            double selectionHeight = OverlayMetrics.SelectionHeight(typeface, _fontSize, pixelsPerDip, _outline);
            double top = (ActualHeight - selectionHeight) / 2.0;

            Rect selection = new Rect(selectionLeft - padX, top, (selectionRight - selectionLeft) + 2.0 * padX, selectionHeight);
            drawingContext.DrawRoundedRectangle(_highlight, null, selection, _cornerRadius, _cornerRadius);
        }
    }

    /// <summary>
    /// Draws a flashing cursor as tall as the selection
    /// </summary>
    internal sealed class TextCursor : FrameworkElement
    {
        // Thin vertical bar
        private const double CursorWidth = 1.6;
        // Windows default blink rate
        private static readonly TimeSpan BlinkInterval = TimeSpan.FromMilliseconds(530);

        // The value the cursor sits in
        private string _text = string.Empty;
        // Cursor position as a character index
        private int _cursorIndex;
        // Size and weight match the overlay
        private double _fontSize = 18.0;
        private FontWeight _weight = FontWeights.Bold;
        // Letter outline width the cursor matches
        private double _outline = 2.0;
        // Pixels pushed right to clear the outline
        private double _nudge = 3.0;
        // Cursor color
        private Brush? _cursorBrush;
        // Shown only while focused
        private bool _show;
        // Blink phase
        private bool _on = true;
        // Drives the blink
        private readonly DispatcherTimer _blink;

        public TextCursor()
        {
            // Timer flips the blink and repaints
            _blink = new DispatcherTimer { Interval = BlinkInterval };
            _blink.Tick += (_, __) => { _on = !_on; InvalidateVisual(); };
        }

        /// <summary>The value the cursor sits in</summary>
        public string Text
        {
            get => _text;
            set { _text = value ?? string.Empty; Restart(); }
        }

        /// <summary>Cursor position as a character index</summary>
        public int CursorIndex
        {
            get => _cursorIndex;
            set { _cursorIndex = value; Restart(); }
        }

        /// <summary>Letter size kept equal to the overlay</summary>
        public double FontSize
        {
            get => _fontSize;
            set { _fontSize = value; InvalidateVisual(); }
        }

        /// <summary>Letter weight kept equal to the overlay</summary>
        public FontWeight Weight
        {
            get => _weight;
            set { _weight = value; InvalidateVisual(); }
        }

        /// <summary>Letter outline width the cursor matches</summary>
        public double Outline
        {
            get => _outline;
            set { _outline = value; InvalidateVisual(); }
        }

        /// <summary>Pixels pushed right to clear the outline</summary>
        public double Nudge
        {
            get => _nudge;
            set { _nudge = value; InvalidateVisual(); }
        }

        /// <summary>Cursor color</summary>
        public Brush? CursorBrush
        {
            get => _cursorBrush;
            set { _cursorBrush = value; InvalidateVisual(); }
        }

        /// <summary>Whether the cursor shows</summary>
        public bool Show
        {
            get => _show;
            set
            {
                if (_show == value) return;
                _show = value;
                // Solid then blink while focused
                _on = true;
                if (_show) _blink.Start();
                else _blink.Stop();
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Resets to solid and restarts the blink on move
        /// </summary>
        private void Restart()
        {
            _on = true;
            if (_show)
            {
                _blink.Stop();
                _blink.Start();
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            // Nothing to draw when hidden or off
            if (!_show || !_on || _cursorBrush == null || _fontSize <= 0) return;

            int index = Math.Clamp(_cursorIndex, 0, _text.Length);
            Typeface typeface = OverlayMetrics.Face(_weight);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            double total;
            double[] advances = OverlayMetrics.Advances(_text, typeface, _fontSize, pixelsPerDip, out total);

            double wordLeft = OverlayMetrics.WordLeft(ActualWidth, total);
            double cursorX = wordLeft + advances[index] + _nudge;

            // As tall as the selection and centered the same
            double selectionHeight = OverlayMetrics.SelectionHeight(typeface, _fontSize, pixelsPerDip, _outline);
            double top = (ActualHeight - selectionHeight) / 2.0;

            drawingContext.DrawRectangle(_cursorBrush, null, new Rect(cursorX, top, CursorWidth, selectionHeight));
        }
    }
}
