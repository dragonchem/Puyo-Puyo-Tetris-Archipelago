using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Puyo_Puyo_Tetris_Archipelago.Views.Controls.Shapes
{
    /// <summary>
    /// Rasterizes frozen drawings to bitmaps on a dedicated background thread so the UI thread never blocks
    /// </summary>
    internal static class AsyncRenderer
    {
        // Lazily started worker dispatcher to run all the renders
        private static Dispatcher? _worker;
        private static readonly object Gate = new object();

        /// <summary>
        /// Spins up the single worker thread the first time it is needed
        /// </summary>
        private static Dispatcher Worker()
        {
            if (_worker != null) return _worker;
            lock (Gate)
            {
                if (_worker != null) return _worker;

                ManualResetEventSlim ready = new ManualResetEventSlim(false);
                Thread thread = new Thread(() =>
                {
                    // Hand the dispatcher back then pump messages forever
                    _worker = Dispatcher.CurrentDispatcher;
                    ready.Set();
                    Dispatcher.Run();
                });
                thread.IsBackground = true;
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                ready.Wait();
                return _worker!;
            }
        }

        /// <summary>
        /// Renders a frozen drawing to a bitmap off thread
        /// </summary>
        public static void Render(DrawingGroup frozenContent, int pixelWidth, int pixelHeight, double dpi, Action<RenderTargetBitmap> onDone)
        {
            // Where the result gets delivered
            Dispatcher caller = Dispatcher.CurrentDispatcher;

            Worker().BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                // Rasterize the frozen drawing on the worker thread
                DrawingVisual visual = new DrawingVisual();
                using (DrawingContext context = visual.RenderOpen())
                    context.DrawDrawing(frozenContent);

                RenderTargetBitmap rendered = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
                rendered.Render(visual);
                rendered.Freeze();

                // Frozen bitmap is safe to touch from the UI thread
                caller.BeginInvoke(DispatcherPriority.Render, new Action(() => onDone(rendered)));
            }));
        }
    }
}
