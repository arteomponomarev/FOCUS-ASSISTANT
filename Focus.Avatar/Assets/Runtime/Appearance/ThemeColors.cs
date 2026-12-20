using System;
using System.Globalization;

namespace Focus.Appearance
{
    public static class ThemeColors
    {
        public const string LightBackground = "#F6F5FA", LightSurface = "#FFFFFF", LightText = "#231D35", LightAccent = "#5232CD";
        public const string DarkBackground = "#171421", DarkSurface = "#211D31", DarkText = "#F0EDF7", DarkAccent = "#CEBCFF";

        public static bool IsColor(string value) =>
            value != null && value.Length == 7 && value[0] == '#' &&
            !string.Equals(value, "#FF00FF", StringComparison.OrdinalIgnoreCase) &&
            uint.TryParse(value.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);

        public static double Contrast(string first, string second)
        {
            var a = Luminance(first);
            var b = Luminance(second);
            return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
        }

        public static bool IsDark(string background) => Luminance(background) < .179;

        public static string OnAccent(string accent) => IsDark(accent) ? "#FFFFFF" : "#000000";

        public static bool IsReadable(string background, string surface, string text, string accent) =>
            IsColor(background) && IsColor(surface) && IsColor(text) && IsColor(accent) &&
            Contrast(text, background) >= 4.5 && Contrast(text, surface) >= 4.5 &&
            Contrast(accent, background) >= 3 && Contrast(accent, surface) >= 3;

        private static double Luminance(string color)
        {
            var rgb = uint.Parse(color.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return .2126 * Channel((rgb >> 16) & 255) + .7152 * Channel((rgb >> 8) & 255) + .0722 * Channel(rgb & 255);
        }

        private static double Channel(uint byteValue)
        {
            var value = byteValue / 255d;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
    }
}
