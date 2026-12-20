using System.Windows;
using System.Windows.Media;

namespace Bloxstrap
{
    // One place for the mark's colours. The accent is the settings blue from
    // the shell; the surfaces mirror UI/Style/Light.xaml and Dark.xaml so
    // the window brush and the theme dictionary can never drift apart.
    static class Branding
    {
        public static readonly Color Accent = Color.FromRgb(0x3D, 0xAB, 0xFF);
        public static readonly Color AccentHover = Color.FromRgb(0x5C, 0xB8, 0xFF);

        public static readonly Color SurfaceLight = Color.FromRgb(0xF1, 0xF1, 0xF4);
        public static readonly Color SurfaceDark = Color.FromRgb(0x1E, 0x1E, 0x1E);

        // Wpf.Ui's Accent.Apply derives its own ramp and picks a label colour
        // from the accent's luminance. We write the keys ourselves so the
        // exact blue holds and the label stays dark on the light-blue fill.
        public static void ApplyAccent(bool dark)
        {
            var resources = Application.Current.Resources;

            Color primary = Color.FromRgb(0x2B, 0x9B, 0xF0);
            Color tertiary = Color.FromRgb(0x5C, 0xB8, 0xFF);
            Color onAccent = Colors.Black;

            resources["SystemAccentColor"] = Accent;
            resources["SystemAccentColorPrimary"] = primary;
            resources["SystemAccentColorSecondary"] = Accent;
            resources["SystemAccentColorTertiary"] = tertiary;

            resources["SystemAccentColorBrush"] = new SolidColorBrush(Accent);
            resources["SystemAccentColorPrimaryBrush"] = new SolidColorBrush(primary);
            resources["SystemAccentColorSecondaryBrush"] = new SolidColorBrush(Accent);
            resources["SystemAccentColorTertiaryBrush"] = new SolidColorBrush(tertiary);
            resources["AccentFillColorDefaultBrush"] = new SolidColorBrush(Accent);
            resources["AccentFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(0xCC, Accent.R, Accent.G, Accent.B));
            resources["AccentFillColorTertiaryBrush"] = new SolidColorBrush(Color.FromArgb(0x99, Accent.R, Accent.G, Accent.B));
            resources["AccentTextFillColorPrimaryBrush"] = new SolidColorBrush(Accent);
            resources["AccentTextFillColorSecondaryBrush"] = new SolidColorBrush(tertiary);
            resources["AccentTextFillColorTertiaryBrush"] = new SolidColorBrush(primary);
            resources["AccentFillColorSelectedTextBackgroundBrush"] = new SolidColorBrush(Accent);
            resources["SystemFillColorAttentionBrush"] = new SolidColorBrush(Accent);

            // Label on top of the accent - always dark, in both themes.
            resources["TextOnAccentFillColorPrimary"] = onAccent;
            resources["TextOnAccentFillColorSecondary"] = Color.FromArgb(0xCC, 0x00, 0x00, 0x00);
            resources["TextOnAccentFillColorDisabled"] = Color.FromArgb(0x99, 0x00, 0x00, 0x00);
            resources["TextOnAccentFillColorSelectedText"] = onAccent;
        }
    }
}
