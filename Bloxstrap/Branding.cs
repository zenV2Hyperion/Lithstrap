using System.Windows;
using System.Windows.Media;

namespace Bloxstrap
{
    // One place for the mark's colours. The accent is the red from
    // Lithstrap.ico; the surfaces mirror UI/Style/Light.xaml and Dark.xaml so
    // the window brush and the theme dictionary can never drift apart.
    static class Branding
    {
        public static readonly Color Accent = Color.FromRgb(0xF9, 0x04, 0x2C);
        public static readonly Color AccentHover = Color.FromRgb(0xFF, 0x27, 0x45);

        public static readonly Color SurfaceLight = Color.FromRgb(0xF1, 0xF1, 0xF4);
        public static readonly Color SurfaceDark = Color.FromRgb(0x0C, 0x0C, 0x10);

        // Wpf.Ui's Accent.Apply derives its own ramp and then picks a label
        // colour from the accent's luminance - which lands on near-black for
        // this red and leaves the Primary button unreadable. Writing the keys
        // ourselves keeps the exact brand red and pins the label to white.
        public static void ApplyAccent(bool dark)
        {
            var resources = Application.Current.Resources;

            Color primary = dark ? Color.FromRgb(0xFF, 0x27, 0x45) : Color.FromRgb(0xD4, 0x00, 0x22);
            Color tertiary = dark ? Color.FromRgb(0xFF, 0x8A, 0x9A) : Color.FromRgb(0xFF, 0x65, 0x7D);

            resources["SystemAccentColor"] = Accent;
            resources["SystemAccentColorPrimary"] = primary;
            resources["SystemAccentColorSecondary"] = Accent;
            resources["SystemAccentColorTertiary"] = tertiary;

            resources["SystemAccentColorBrush"] = new SolidColorBrush(Accent);
            resources["SystemAccentColorPrimaryBrush"] = new SolidColorBrush(primary);
            resources["SystemAccentColorSecondaryBrush"] = new SolidColorBrush(Accent);
            resources["SystemAccentColorTertiaryBrush"] = new SolidColorBrush(tertiary);
            resources["AccentFillColorDefaultBrush"] = new SolidColorBrush(Accent);
            resources["AccentFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(0xE6, Accent.R, Accent.G, Accent.B));
            resources["AccentFillColorTertiaryBrush"] = new SolidColorBrush(Color.FromArgb(0xB3, Accent.R, Accent.G, Accent.B));
            resources["AccentTextFillColorPrimaryBrush"] = new SolidColorBrush(Accent);
            resources["AccentTextFillColorSecondaryBrush"] = new SolidColorBrush(tertiary);
            resources["AccentTextFillColorTertiaryBrush"] = new SolidColorBrush(primary);
            resources["AccentFillColorSelectedTextBackgroundBrush"] = new SolidColorBrush(Accent);
            resources["SystemFillColorAttentionBrush"] = new SolidColorBrush(Accent);

            // Label on top of the accent - always white, in both themes.
            resources["TextOnAccentFillColorPrimary"] = Colors.White;
            resources["TextOnAccentFillColorSecondary"] = Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF);
            resources["TextOnAccentFillColorDisabled"] = Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF);
            resources["TextOnAccentFillColorSelectedText"] = Colors.White;
        }
    }
}
