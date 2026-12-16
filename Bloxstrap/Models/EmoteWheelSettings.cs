namespace Bloxstrap.Models
{
    public sealed class EmoteWheelSettings
    {
        public string CenterColor { get; set; } = "#0B2A55";

        public string? CenterColorEnd { get; set; }

        public string LineColor { get; set; } = "#4FA8FF";

        public string BackgroundColor { get; set; } = "#06162E";

        public double BackgroundOpacity { get; set; } = 0.6;

        public string GlowColor { get; set; } = "#2F8CFF";

        public string? GlowColorEnd { get; set; }

        public string MarkerColor { get; set; } = "#9FD0FF";

        public double WheelOpacity { get; set; } = 1.0;

        public bool RecolorEditor { get; set; } = true;

        public bool RecolorIcons { get; set; }

        public string IconColor { get; set; } = "#4FA8FF";

        public EmoteImagePlacement CenterImage { get; set; } = new();

        public EmoteImagePlacement BackgroundImage { get; set; } = new();

        public string? PresetName { get; set; } = "Midnight";

        public string ModName { get; set; } = "Emote wheel";

        public string RobloxVersion { get; set; } = "";

        public DateTime GeneratedUtc { get; set; }

        // Overlay files written under Paths.Modifications by the last apply.
        // Kept so regenerate/remove only ever touches files this feature owns.
        public List<string> GeneratedFiles { get; set; } = new();

        [JsonIgnore]
        public bool IsApplied => GeneratedFiles != null && GeneratedFiles.Count > 0;
    }
}
