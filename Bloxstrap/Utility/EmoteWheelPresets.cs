namespace Bloxstrap.Utility
{
    internal sealed class EmoteWheelPreset
    {
        public string Key { get; init; } = "";

        public string DisplayName { get; init; } = "";

        public string CenterColor { get; init; } = "#0B2A55";

        public string? CenterColorEnd { get; init; }

        public string LineColor { get; init; } = "#4FA8FF";

        public string BackgroundColor { get; init; } = "#06162E";

        public double BackgroundOpacity { get; init; } = 0.6;

        public string GlowColor { get; init; } = "#2F8CFF";

        public string? GlowColorEnd { get; init; }

        public string MarkerColor { get; init; } = "#9FD0FF";

        public double WheelOpacity { get; init; } = 1.0;

        public string IconColor { get; init; } = "#4FA8FF";
    }

    internal static class EmoteWheelPresets
    {
        public static IReadOnlyList<EmoteWheelPreset> All { get; } = new List<EmoteWheelPreset>
        {
            new()
            {
                Key = "Midnight",
                DisplayName = Strings.Menu_Emotes_Preset_Midnight,
                CenterColor = "#0B2A55",
                CenterColorEnd = null,
                LineColor = "#4FA8FF",
                BackgroundColor = "#06162E",
                BackgroundOpacity = 0.6,
                GlowColor = "#2F8CFF",
                GlowColorEnd = null,
                MarkerColor = "#9FD0FF",
                WheelOpacity = 1.0,
                IconColor = "#4FA8FF"
            },
            new()
            {
                Key = "Ocean",
                DisplayName = Strings.Menu_Emotes_Preset_Ocean,
                CenterColor = "#063B4A",
                CenterColorEnd = "#0B5F73",
                LineColor = "#5EEAD4",
                BackgroundColor = "#03222B",
                BackgroundOpacity = 0.7,
                GlowColor = "#22D3EE",
                GlowColorEnd = "#67E8F9",
                MarkerColor = "#CCFBF1",
                WheelOpacity = 1.0,
                IconColor = "#5EEAD4"
            },
            new()
            {
                Key = "Ember",
                DisplayName = Strings.Menu_Emotes_Preset_Ember,
                CenterColor = "#3B0D06",
                CenterColorEnd = "#7C1D0C",
                LineColor = "#FF8A4C",
                BackgroundColor = "#1A0705",
                BackgroundOpacity = 0.7,
                GlowColor = "#FF4D1A",
                GlowColorEnd = "#FFB347",
                MarkerColor = "#FFD7A8",
                WheelOpacity = 1.0,
                IconColor = "#FF8A4C"
            },
            new()
            {
                Key = "Neon",
                DisplayName = Strings.Menu_Emotes_Preset_Neon,
                CenterColor = "#2A0A4A",
                CenterColorEnd = "#4C1D95",
                LineColor = "#E879F9",
                BackgroundColor = "#150526",
                BackgroundOpacity = 0.65,
                GlowColor = "#C026D3",
                GlowColorEnd = "#22D3EE",
                MarkerColor = "#F5D0FE",
                WheelOpacity = 1.0,
                IconColor = "#E879F9"
            },
            new()
            {
                Key = "Mint",
                DisplayName = Strings.Menu_Emotes_Preset_Mint,
                CenterColor = "#0B3B2E",
                CenterColorEnd = "#14532D",
                LineColor = "#6EE7B7",
                BackgroundColor = "#052E1F",
                BackgroundOpacity = 0.65,
                GlowColor = "#10B981",
                GlowColorEnd = "#A7F3D0",
                MarkerColor = "#D1FAE5",
                WheelOpacity = 1.0,
                IconColor = "#6EE7B7"
            },
            new()
            {
                Key = "Sakura",
                DisplayName = Strings.Menu_Emotes_Preset_Sakura,
                CenterColor = "#3B0A24",
                CenterColorEnd = "#831843",
                LineColor = "#F9A8D4",
                BackgroundColor = "#1F0714",
                BackgroundOpacity = 0.65,
                GlowColor = "#EC4899",
                GlowColorEnd = "#FBCFE8",
                MarkerColor = "#FCE7F3",
                WheelOpacity = 1.0,
                IconColor = "#F9A8D4"
            },
            new()
            {
                Key = "Gold",
                DisplayName = Strings.Menu_Emotes_Preset_Gold,
                CenterColor = "#2B2110",
                CenterColorEnd = "#4A3512",
                LineColor = "#F5C451",
                BackgroundColor = "#120D06",
                BackgroundOpacity = 0.75,
                GlowColor = "#D4A017",
                GlowColorEnd = "#FDE68A",
                MarkerColor = "#FEF3C7",
                WheelOpacity = 1.0,
                IconColor = "#F5C451"
            },
            new()
            {
                Key = "Mono",
                DisplayName = Strings.Menu_Emotes_Preset_Mono,
                CenterColor = "#1F1F1F",
                CenterColorEnd = "#3A3A3A",
                LineColor = "#E5E5E5",
                BackgroundColor = "#0A0A0A",
                BackgroundOpacity = 0.7,
                GlowColor = "#A3A3A3",
                GlowColorEnd = "#F5F5F5",
                MarkerColor = "#FFFFFF",
                WheelOpacity = 1.0,
                IconColor = "#E5E5E5"
            }
        };
    }
}
