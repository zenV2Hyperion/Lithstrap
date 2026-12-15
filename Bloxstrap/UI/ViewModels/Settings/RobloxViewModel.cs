using Bloxstrap.Integrations;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class RobloxViewModel : NotifyPropertyChangedViewModel
    {
        // The two feature groups are written whole: Roblox gates the visible
        // control on one flag and the service behind it on another, so half a
        // group is a button that opens an empty panel.
        private const string RecordingPreset = "Roblox.Recording";
        private const string ScreenshotsPreset = "Roblox.Screenshots";

        private const string RecordingProbe = "Roblox.Recording.Service";
        private const string ScreenshotsProbe = "Roblox.Screenshots.Keybind";

        private static bool IsDisabled(string probe) =>
            String.Equals(App.FastFlags.GetPreset(probe), "False", StringComparison.OrdinalIgnoreCase);

        private static void SetGroup(string preset, bool disabled) =>
            App.FastFlags.SetPreset(preset, disabled ? "False" : null);

        public bool DisableRecording
        {
            get => IsDisabled(RecordingProbe);
            set
            {
                SetGroup(RecordingPreset, value);
                OnPropertyChanged(nameof(DisableRecording));
            }
        }

        public bool DisableScreenshots
        {
            get => IsDisabled(ScreenshotsProbe);
            set
            {
                SetGroup(ScreenshotsPreset, value);
                OnPropertyChanged(nameof(DisableScreenshots));
            }
        }

        public bool CloseCrashHandler
        {
            get => App.Settings.Prop.CloseCrashHandler;
            set => App.Settings.Prop.CloseCrashHandler = value;
        }

        public bool ConfirmInstanceLaunch
        {
            get => App.Settings.Prop.ConfirmInstanceLaunch;
            set => App.Settings.Prop.ConfirmInstanceLaunch = value;
        }

        public bool RichPresenceEnabled
        {
            get => App.Settings.Prop.UseDiscordRichPresence;
            set
            {
                App.Settings.Prop.UseDiscordRichPresence = value;
                OnPropertyChanged(nameof(RichPresenceEnabled));
            }
        }

        public string ApplicationId => DiscordRichPresence.ApplicationId;

        // The preview card mirrors exactly what the presence sends: the
        // application name Discord prints, the game name as Details, and the
        // Lithstrap line as State. The game name is a placeholder here because
        // the settings process never sees a running session.
        public string PreviewAppName => DiscordRichPresence.ActivityName;

        public string PreviewGameName => "Your experience";

        public string PreviewState => DiscordRichPresence.UsingLithstrapText;
    }
}
