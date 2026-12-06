using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Puyo_Puyo_Tetris_Archipelago.Archipelago.Connection;
using Puyo_Puyo_Tetris_Archipelago.Game.Memory.Adventure;
using Archipelago.MultiClient.Net.MessageLog.Parts;
using ApColor = Archipelago.MultiClient.Net.Models.Color;

namespace Puyo_Puyo_Tetris_Archipelago.Views
{
    /// <summary>
    /// Interaction logic for Tracker.xaml
    /// </summary>
    [ExcludeFromCodeCoverage]
    public partial class APTrackerView : UserControl
    {
        private const int TotalStars = AdventureMemoryModule.StageCount * 3;

        // Column count breakpoints
        private const double WideMinWidth = 1100;
        private const double MediumMinWidth = 650;

        // Min heights so the stacked content still shows
        private const double AdventureStackMinHeight = 520;
        private const double ChatStackMinHeight = 320;

        // Chat font grows with the window, clamped so it stays readable
        private const double ChatLogBaseFontSize = 12;
        private const double ChatInputBaseFontSize = 13;
        private const double ChatFontReferenceHeight = 760;
        private const double ChatFontMinScale = 0.85;
        private const double ChatFontMaxScale = 1.8;

        private readonly AdventureState _adventureState;
        private readonly IArchipelagoConnection _connection;
        private readonly ILogger<APTrackerView> _logger;

        // Socket errors stand out in the chat log
        private static readonly Brush ChatErrorBrush = MakeBrush("#FF6B6B");

        // Cache brushes so repeated chat colors don't rebuild every line
        private readonly Dictionary<string, Brush> _chatBrushes = new Dictionary<string, Brush>();

        // Track whether the log is pinned to the bottom, so we only auto follow when it is
        private bool _chatAtBottom = true;

        // Current layout, default wide
        private LayoutMode layout = LayoutMode.Wide;

        private enum LayoutMode { Wide, Medium, Narrow }

        public APTrackerView(AdventureState adventureState, IArchipelagoConnection connection, ILogger<APTrackerView> logger)
        {
            InitializeComponent();

            _adventureState = adventureState;
            _connection = connection;
            _logger = logger;

            // Draw current state and subscribe to changes
            ShowStages(_adventureState.State ?? BuildLockedStages());
            _adventureState.StateChanged += OnStateChanged;

            SizeChanged += OnSizeChanged;

            // Chat events
            _connection.OnDisconnected += OnChatDisconnected;
            _connection.OnMessage += OnChatMessage;
            _connection.OnError += OnChatError;

            // Header slot name on connect
            _connection.OnConnected += OnConnected;
            UpdateSlotName();

            // Scroll fixes
            ProgressBlock.PreviewMouseWheel += ForwardWheelWhenPassive;
            AdventureBlock.PreviewMouseWheel += ForwardWheelWhenPassive;
        }

        // Chat connection lost
        private void OnChatDisconnected(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() => ChatLog.Document.Blocks.Clear());
        }

        // Connected, refresh the header
        private void OnConnected(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(UpdateSlotName);
        }

        // Fill in the slot we are connected as
        private void UpdateSlotName()
        {
            SlotNameValue.Text = _connection.SlotName ?? "—";
        }

        // Chat message received
        private void OnChatMessage(object? sender, MessagePart[] parts)
        {
            Dispatcher.Invoke(() =>
            {
                Paragraph line = new Paragraph();
                line.Margin = new Thickness(0, 0, 0, 4);

                foreach (MessagePart part in parts)
                {
                    Run run = new Run(part.Text);
                    run.Foreground = BrushFor(part.Color);
                    line.Inlines.Add(run);
                }

                ChatLog.Document.Blocks.Add(line);
            });
        }

        // Error message in chat
        private void OnChatError(object? sender, string message)
        {
            Dispatcher.Invoke(() =>
            {
                Paragraph line = new Paragraph(new Run(message));
                line.Margin = new Thickness(0, 0, 0, 4);
                line.Foreground = ChatErrorBrush;

                ChatLog.Document.Blocks.Add(line);
            });
        }

        // The log never scrolls itself
        private void ChatLog_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ChatScroll.ScrollToVerticalOffset(ChatScroll.VerticalOffset - e.Delta);
            e.Handled = true;
        }

        // Follow new messages unless scrolled up
        private void ChatScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ExtentHeightChange > 0)
            {
                // New message, scroll to bottom if scrolled all the way down
                if (_chatAtBottom) ChatScroll.ScrollToVerticalOffset(ChatScroll.ExtentHeight);
            }
            else
            {
                // Otherwise stay where you were
                _chatAtBottom = ChatScroll.VerticalOffset >= ChatScroll.ScrollableHeight - 1.0;
            }
        }

        // Enter always sends
        private void ChatInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;

            e.Handled = true;

            string text = ChatInput.Text.Trim();
            if (text.Length == 0) return;

            _connection.Say(text);
            ChatInput.Clear();
        }

        // Resolve an archipelago part color to a brush with hex color
        private Brush BrushFor(ApColor color)
        {
            string hex = ColorToHex(color);

            if (_chatBrushes.TryGetValue(hex, out Brush? cached)) return cached;

            Brush brush = MakeBrush(hex);
            _chatBrushes[hex] = brush;
            return brush;
        }

        private static string ColorToHex(ApColor color)
        {
            // Pure black is invisible on the dark log, fall back to the soft body tone
            if (color.R == 0 && color.G == 0 && color.B == 0) return "#C9D4E6";

            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        private static SolidColorBrush MakeBrush(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        // Rerender stages on the UI thread
        private void OnStateChanged(object? sender, AdventureStage[] stages)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(() => ShowStages(stages));
                return;
            }

            ShowStages(stages);
        }

        // Render the actual stages
        private void ShowStages(AdventureStage[] stages)
        {
            try
            {
                StageList.ItemsSource = stages;
                UpdateGoals(stages);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to refresh the tracker.");
            }
        }

        // Render the goals section
        private void UpdateGoals(AdventureStage[] stages)
        {
            int starsCleared = 0;
            foreach (AdventureStage stage in stages) starsCleared += stage.Stars;

            int neededStars = ReadNeededStars();

            // Full count until the options load
            int target = TotalStars;
            if (neededStars > 0) target = neededStars;

            StarsValue.Text = $"{starsCleared} / {target}";

            int goalProgress = 0;
            if (neededStars > 0) goalProgress = Math.Min(100, (int)Math.Round(starsCleared / (double)neededStars * 100.0));
            GoalValue.Text = $"{goalProgress}%";

            // Flash the clear badges once the target is hit
            Visibility badge = Visibility.Collapsed;
            if (neededStars > 0 && starsCleared >= neededStars) badge = Visibility.Visible;
            GoalClearBadge.Visibility = badge;
            StarsClearBadge.Visibility = badge;
        }

        // Calculate goal percentage
        private int ReadNeededStars()
        {
            IReadOnlyDictionary<string, object>? slotData = _connection.SlotData;
            if (slotData == null) return 0;
            if (!slotData.TryGetValue("goal_percentage", out object? value) || value == null) return 0;

            int goalPercentage = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            return (int)Math.Ceiling(goalPercentage / 100.0 * TotalStars);
        }

        // Start with all stages locked
        private static AdventureStage[] BuildLockedStages()
        {
            AdventureStage[] stages = new AdventureStage[AdventureMemoryModule.StageCount];

            for (int i = 0; i < stages.Length; i++)
            {
                int act = i / 10 + 1;
                int stage = i % 10 + 1;

                // 1-1 is open from the start
                bool unlocked = act == 1 && stage == 1;

                stages[i] = new AdventureStage(
                    Act: act,
                    Stage: stage,
                    GameCleared: false,
                    ApUnlocked: unlocked,
                    Stars: 0,
                    Visited: false,
                    Score: 0u);
            }

            return stages;
        }

        // Change the layout when the window is resized
        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Font scaling runs on every resize, not just when the column layout flips
            ScaleChatFont();

            LayoutMode wanted = LayoutMode.Narrow;
            if (ActualWidth >= WideMinWidth) wanted = LayoutMode.Wide;
            else if (ActualWidth >= MediumMinWidth) wanted = LayoutMode.Medium;

            if (wanted == layout) return;
            layout = wanted;
            ApplyLayout(wanted);
        }

        // Grow the chat text gently with the window height, clamped both ways
        private void ScaleChatFont()
        {
            double scale = ActualHeight / ChatFontReferenceHeight;
            if (scale < ChatFontMinScale) scale = ChatFontMinScale;
            if (scale > ChatFontMaxScale) scale = ChatFontMaxScale;

            ChatLog.FontSize = ChatLogBaseFontSize * scale;
            ChatInput.FontSize = ChatInputBaseFontSize * scale;
        }

        // Move elements around to match the layout
        private void ApplyLayout(LayoutMode mode)
        {
            Detach(ProgressBlock);
            Detach(AdventureBlock);
            Detach(ChatBlock);

            BodyRoot.Children.Clear();
            BodyRoot.ColumnDefinitions.Clear();
            BodyRoot.RowDefinitions.Clear();

            if (mode == LayoutMode.Wide) BuildWide();
            else if (mode == LayoutMode.Medium) BuildMedium();
            else BuildNarrow();
        }

        // Wide = 3 columns each scrollable
        private void BuildWide()
        {
            BodyRoot.ColumnDefinitions.Add(StarColumn(1));
            BodyRoot.ColumnDefinitions.Add(StarColumn(1));
            BodyRoot.ColumnDefinitions.Add(StarColumn(1));

            SetColumnScroll(ScrollBarVisibility.Auto);

            PlaceColumn(ProgressBlock, 0, new Thickness(0, 0, 6, 0));
            PlaceColumn(AdventureBlock, 1, new Thickness(6, 0, 6, 0));
            PlaceColumn(ChatBlock, 2, new Thickness(6, 0, 0, 0));
        }

        // Medium = 2 columns, left side stacked with chat on right side
        private void BuildMedium()
        {
            BodyRoot.ColumnDefinitions.Add(StarColumn(3));
            BodyRoot.ColumnDefinitions.Add(StarColumn(2));

            SetColumnScroll(ScrollBarVisibility.Disabled);

            ProgressBlock.Margin = new Thickness(0, 22, 0, 12);
            ProgressBlock.MinHeight = 0;
            AdventureBlock.Margin = new Thickness(0, 0, 0, 0);
            AdventureBlock.MinHeight = AdventureStackMinHeight;

            StackPanel stack = new StackPanel();
            stack.Children.Add(ProgressBlock);
            stack.Children.Add(AdventureBlock);

            ScrollViewer scroll = WrapInScroll(stack);
            Grid.SetColumn(scroll, 0);
            BodyRoot.Children.Add(scroll);

            // Chat stays put so its input never scrolls away
            ChatBlock.Margin = new Thickness(10, 0, 0, 0);
            ChatBlock.MinHeight = 0;
            Grid.SetColumn(ChatBlock, 1);
            BodyRoot.Children.Add(ChatBlock);
        }

        // Everything stacked in a single scroll
        private void BuildNarrow()
        {
            BodyRoot.ColumnDefinitions.Add(StarColumn(1));

            SetColumnScroll(ScrollBarVisibility.Disabled);

            ProgressBlock.Margin = new Thickness(0, 22, 0, 12);
            ProgressBlock.MinHeight = 0;
            AdventureBlock.Margin = new Thickness(0, 0, 0, 12);
            AdventureBlock.MinHeight = AdventureStackMinHeight;
            ChatBlock.Margin = new Thickness(0, 0, 0, 0);
            ChatBlock.MinHeight = ChatStackMinHeight;

            StackPanel stack = new StackPanel();
            stack.Children.Add(ProgressBlock);
            stack.Children.Add(AdventureBlock);
            stack.Children.Add(ChatBlock);

            ScrollViewer scroll = WrapInScroll(stack);
            Grid.SetColumn(scroll, 0);
            BodyRoot.Children.Add(scroll);
        }

        private void PlaceColumn(FrameworkElement block, int column, Thickness margin)
        {
            block.Margin = margin;
            block.MinHeight = 0;
            Grid.SetColumn(block, column);
            BodyRoot.Children.Add(block);
        }

        // Set to make sure scrollbar is enabled or disabled for the current layout
        private void SetColumnScroll(ScrollBarVisibility mode)
        {
            ProgressBlock.VerticalScrollBarVisibility = mode;
            AdventureBlock.VerticalScrollBarVisibility = mode;
        }

        // Fix to make scroll function correctly
        private static void ForwardWheelWhenPassive(object sender, MouseWheelEventArgs e)
        {
            ScrollViewer block = (ScrollViewer)sender;
            if (block.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled) return;
            if (e.Handled) return;

            e.Handled = true;
            MouseWheelEventArgs forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta);
            forwarded.RoutedEvent = MouseWheelEvent;
            forwarded.Source = block;
            UIElement? parent = block.Parent as UIElement;
            if (parent != null) parent.RaiseEvent(forwarded);
        }

        private static ScrollViewer WrapInScroll(UIElement content)
        {
            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = content;
            return scroll;
        }

        private static ColumnDefinition StarColumn(double weight)
        {
            ColumnDefinition column = new ColumnDefinition();
            column.Width = new GridLength(weight, GridUnitType.Star);
            return column;
        }

        // Unparent an element so we can move it on ui
        private static void Detach(FrameworkElement element)
        {
            DependencyObject parent = element.Parent;
            if (parent is Panel panel) panel.Children.Remove(element);
            else if (parent is Decorator decorator) decorator.Child = null;
            else if (parent is ContentControl content) content.Content = null;
        }
    }
}
