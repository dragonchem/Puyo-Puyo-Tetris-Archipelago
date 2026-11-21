using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using DependencyPropertyGenerator;
using Puyo_Puyo_Tetris_Archipelago.Views.Controls.Shapes;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls
{
    /// <summary>
    /// PPT styled textbox
    /// </summary>

    // Background fill behind the text
    [DependencyProperty<Brush>("Fill", DefaultValueExpression = "MakeGradient(\"#C98CF0\", \"#9E55E0\")")]
    // Inner outline color and thickness
    [DependencyProperty<Brush>("InnerOutlineBrush", DefaultValueExpression = "System.Windows.Media.Brushes.White")]
    [DependencyProperty<double>("InnerOutlineWidth", DefaultValue = 0.0)]
    // Outer outline color and thickness
    [DependencyProperty<Brush>("OuterOutlineBrush", DefaultValueExpression = "MakeBrush(\"#5800B0\")")]
    [DependencyProperty<double>("OuterOutlineWidth", DefaultValue = 3.0)]
    // What the overlay draws
    [DependencyProperty<string>("DisplayText", DefaultValue = "")]
    public partial class PptTextBox : TextBox
    {
        // Selected style on focus
        private static readonly Brush OrangeFill = MakeGradient("#FFCF58", "#F76908");
        private static readonly Brush YellowText = MakeBrush("#FFFF02");

        // Font the overlay and hidden text both use
        private static readonly FontFamily OverlayFont = new FontFamily("Arial Rounded MT Bold, Segoe UI, Arial");
        private const double OverlayFontSize = 18.0;

        // Shared template built once and reused per instance
        private static readonly ControlTemplate ShapeTemplate = BuildTemplate();

        // Our selection and cursor from the template
        private TextSelectionHighlight? _selection;
        private TextCursor? _cursor;

        public PptTextBox()
        {
            // Hide the native text
            Foreground = Brushes.Transparent;
            // Hide the native cursor
            CaretBrush = Brushes.Transparent;
            // Hide the native selection
            SelectionOpacity = 0.0;
            Background = Brushes.Transparent;

            // Match the overlay font and weight
            FontFamily = OverlayFont;
            FontSize = OverlayFontSize;
            FontWeight = FontWeights.Bold;
            BorderThickness = new Thickness(0);
            Padding = new Thickness(12, 6, 12, 6);
            HorizontalContentAlignment = HorizontalAlignment.Center;
            VerticalContentAlignment = VerticalAlignment.Center;
            // Center the hidden text
            TextAlignment = TextAlignment.Center;

            // Low floor so an explicit Height sets the size
            MinHeight = 24;
            MinWidth = 80;

            Template = ShapeTemplate;

            // Redraw when the selection or focus changes
            SelectionChanged += (_, __) => RefreshOverlay();
            GotKeyboardFocus += (_, __) => RefreshOverlay();
            LostKeyboardFocus += (_, __) => RefreshOverlay();
        }

        // Refresh the overlay on text change
        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            RefreshDisplay();
            RefreshOverlay();
        }

        // Grab the template parts and sync
        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _selection = GetTemplateChild("PART_Selection") as TextSelectionHighlight;
            if (_selection != null)
            {
                // Set up the selection
                _selection.FontSize = OverlayFontSize;
                _selection.Weight = FontWeights.Bold;
                _selection.Outline = 2.0;
                _selection.CornerRadius = 4.0;
                _selection.Highlight = MakeBrush("#9E55E0");
            }

            _cursor = GetTemplateChild("PART_Cursor") as TextCursor;
            if (_cursor != null)
            {
                // Set up the cursor
                _cursor.FontSize = OverlayFontSize;
                _cursor.Weight = FontWeights.Bold;
                _cursor.Outline = 2.0;
                _cursor.Nudge = 0.0;
                _cursor.CursorBrush = MakeBrush("#5800B0");
            }
            RefreshDisplay();
            RefreshOverlay();
        }

        /// <summary>
        /// Push the display value to the overlay
        /// </summary>
        private void RefreshDisplay()
        {
            DisplayText = Text ?? string.Empty;
        }

        /// <summary>
        /// Update the selection and cursor
        /// </summary>
        private void RefreshOverlay()
        {
            if (_selection != null)
            {
                // Show only while focused with selected text
                bool showSelection = IsKeyboardFocused && SelectionLength > 0;
                _selection.Text = DisplayText;
                _selection.SelectionStart = SelectionStart;
                _selection.SelectionLength = showSelection ? SelectionLength : 0;
            }

            if (_cursor != null)
            {
                // Cursor shows while focused
                _cursor.Text = DisplayText;
                _cursor.CursorIndex = CaretIndex;
                _cursor.Show = IsKeyboardFocused;
            }
        }

        /// <summary>
        /// Build the control template
        /// </summary>
        private static ControlTemplate BuildTemplate()
        {
            FrameworkElementFactory shape = new FrameworkElementFactory(typeof(PptShape));
            shape.Name = "Backdrop";
            shape.SetValue(PptShape.ScalableProperty, true);
            shape.SetValue(PptShape.ShowDotsProperty, false);

            // Clockwise or the content box collapses
            shape.SetValue(PptShape.Point1Property, new Point(0, 0));
            shape.SetValue(PptShape.Point2Property, new Point(100, 0));
            shape.SetValue(PptShape.Point3Property, new Point(100, 100));
            shape.SetValue(PptShape.Point4Property, new Point(0, 100));

            // No shadow until selected
            shape.SetValue(PptShape.ShadowOffsetProperty, new Vector(0, 0));

            // Forward our styling to the shape
            shape.SetBinding(PptShape.FillProperty, TemplateBind(nameof(Fill)));
            shape.SetBinding(PptShape.InnerOutlineBrushProperty, TemplateBind(nameof(InnerOutlineBrush)));
            shape.SetBinding(PptShape.InnerOutlineWidthProperty, TemplateBind(nameof(InnerOutlineWidth)));
            shape.SetBinding(PptShape.OuterOutlineBrushProperty, TemplateBind(nameof(OuterOutlineBrush)));
            shape.SetBinding(PptShape.OuterOutlineWidthProperty, TemplateBind(nameof(OuterOutlineWidth)));

            // Layers share one cell
            FrameworkElementFactory layers = new FrameworkElementFactory(typeof(Grid));

            // Selection on the bottom
            FrameworkElementFactory selection = new FrameworkElementFactory(typeof(TextSelectionHighlight));
            selection.Name = "PART_Selection";
            selection.SetValue(IsHitTestVisibleProperty, false);
            layers.AppendChild(selection);

            // The outlined letters you read
            FrameworkElementFactory display = new FrameworkElementFactory(typeof(OutlinedText));
            display.Name = "Display";
            display.SetValue(OutlinedText.ScalableProperty, false);
            display.SetValue(OutlinedText.FontSizeProperty, 18.0);
            display.SetValue(OutlinedText.TextBrushProperty, Brushes.White);
            display.SetValue(OutlinedText.OutlineBrushProperty, MakeBrush("#5800B0"));
            display.SetValue(OutlinedText.OutlineThicknessProperty, 2.0);
            display.SetValue(OutlinedText.ShadowOffsetProperty, new Vector(0, 0));
            display.SetValue(IsHitTestVisibleProperty, false);
            display.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            display.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            display.SetBinding(OutlinedText.TextProperty, TemplateBind(nameof(DisplayText)));
            layers.AppendChild(display);

            // The editable surface on top
            FrameworkElementFactory host = new FrameworkElementFactory(typeof(ScrollViewer));
            host.Name = "PART_ContentHost";
            host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            host.SetBinding(MarginProperty, TemplateBind(nameof(Padding)));
            layers.AppendChild(host);

            // Flashing cursor on top
            FrameworkElementFactory cursor = new FrameworkElementFactory(typeof(TextCursor));
            cursor.Name = "PART_Cursor";
            cursor.SetValue(IsHitTestVisibleProperty, false);
            layers.AppendChild(cursor);

            shape.AppendChild(layers);

            ControlTemplate template = new ControlTemplate(typeof(PptTextBox)) { VisualTree = shape };

            // Style while focused
            Trigger focus = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(PptShape.FillProperty, OrangeFill, "Backdrop"));
            focus.Setters.Add(new Setter(PptShape.ShadowOffsetProperty, new Vector(0, 3), "Backdrop"));
            focus.Setters.Add(new Setter(OutlinedText.TextBrushProperty, YellowText, "Display"));
            template.Triggers.Add(focus);

            return template;
        }

        /// <summary>
        /// Binding back to the templated PptTextBox for a given property
        /// </summary>
        private static Binding TemplateBind(string path)
        {
            return new Binding(path) { RelativeSource = RelativeSource.TemplatedParent };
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
                90);
            brush.Freeze();
            return brush;
        }
    }
}
