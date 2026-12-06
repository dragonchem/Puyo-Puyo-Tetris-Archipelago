using System;
using System.Windows.Media;

namespace Puyo_Puyo_Tetris_Archipelago.Views
{
    /// <summary>
    /// Fonts we bundle in the exe
    /// </summary>
    public static class AppFonts
    {
        private static readonly Uri Root = new Uri("pack://application:,,,/");
        public static readonly FontFamily Rounded = new FontFamily(Root, "./Resources/#Arial Rounded MT, Arial Rounded MT, Arial");
        public static readonly FontFamily Display = new FontFamily(Root, "./Resources/#Arial, Arial");
        public static readonly FontFamily Mono = new FontFamily(Root, "./Resources/#Arial, Arial");
    }
}
