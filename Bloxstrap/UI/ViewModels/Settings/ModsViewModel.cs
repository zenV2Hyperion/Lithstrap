using System.Windows;
using System.Windows.Input;

using Microsoft.Win32;

using Windows.Win32;
using Windows.Win32.UI.Shell;
using Windows.Win32.Foundation;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Models.SettingTasks;
using Bloxstrap.AppData;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class ModsViewModel : NotifyPropertyChangedViewModel
    {
        private void OpenModsFolder() => Process.Start("explorer.exe", Paths.Modifications);

        private readonly Dictionary<string, byte[]> FontHeaders = new()
        {
            { "ttf", new byte[4] { 0x00, 0x01, 0x00, 0x00 } },
            { "otf", new byte[4] { 0x4F, 0x54, 0x54, 0x4F } },
            { "ttc", new byte[4] { 0x74, 0x74, 0x63, 0x66 } } 
        };

        private void ManageCustomFont()
        {
            if (!String.IsNullOrEmpty(TextFontTask.NewState))
            {
                TextFontTask.NewState = "";
            }
            else
            {
                var dialog = new OpenFileDialog
                {
                    Filter = $"{Strings.Menu_FontFiles}|*.ttf;*.otf;*.ttc"
                };

                if (dialog.ShowDialog() != true)
                    return;

                string type = dialog.FileName.Substring(dialog.FileName.Length-3, 3).ToLowerInvariant();

                if (!FontHeaders.ContainsKey(type) 
                    || !FontHeaders.Any(x => File.ReadAllBytes(dialog.FileName).Take(4).SequenceEqual(x.Value)))
                {
                    Frontend.ShowMessageBox(Strings.Menu_Mods_Misc_CustomFont_Invalid, MessageBoxImage.Error);
                    return;
                }

                TextFontTask.NewState = dialog.FileName;
            }

            OnPropertyChanged(nameof(ChooseCustomFontVisibility));
            OnPropertyChanged(nameof(DeleteCustomFontVisibility));
        }

        public ICommand OpenModsFolderCommand => new RelayCommand(OpenModsFolder);

        // Roblox has shipped the death sound under several names; the client
        // only asks for one of them per build, so the same bytes are written to
        // all of them and whichever the build looks for is already there.
        private static readonly string[] DeathSoundTargets =
        {
            @"content\sounds\uuhhh.mp3",
            @"content\sounds\uuhhh.wav",
            @"content\sounds\uuhhh.ogg",
            @"content\sounds\ouch.ogg",
            @"content\sounds\OOF.ogg"
        };

        private static readonly string[] CursorTargets =
        {
            @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",
            @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png"
        };

        private static readonly string[] ShiftLockTargets =
        {
            @"content\textures\MouseLockedCursor.png"
        };

        public ModsViewModel()
        {
            // The saved paths are the state. Setting OriginalState fills NewState
            // with them without queueing a write, so a saved mod is not reapplied
            // on every visit to the page.
            DeathSoundTask.OriginalState = App.Settings.Prop.CustomDeathSound;
            CursorFileTask.OriginalState = App.Settings.Prop.CustomCursor;
            ShiftLockTask.OriginalState = App.Settings.Prop.CustomShiftLockIcon;
        }

        public CustomFileModTask DeathSoundTask { get; } = new("DeathSound", DeathSoundTargets);

        public CustomFileModTask CursorFileTask { get; } = new("CustomCursor", CursorTargets);

        public CustomFileModTask ShiftLockTask { get; } = new("ShiftLockIcon", ShiftLockTargets);

        public string DeathSoundName => DescribePath(App.Settings.Prop.CustomDeathSound);

        public string CustomCursorName => DescribePath(App.Settings.Prop.CustomCursor);

        public string ShiftLockIconName => DescribePath(App.Settings.Prop.CustomShiftLockIcon);

        public Visibility ChooseDeathSoundVisibility => VisibleWhenUnset(App.Settings.Prop.CustomDeathSound);

        public Visibility RemoveDeathSoundVisibility => VisibleWhenSet(App.Settings.Prop.CustomDeathSound);

        public Visibility ChooseCustomCursorVisibility => VisibleWhenUnset(App.Settings.Prop.CustomCursor);

        public Visibility RemoveCustomCursorVisibility => VisibleWhenSet(App.Settings.Prop.CustomCursor);

        public Visibility ChooseShiftLockIconVisibility => VisibleWhenUnset(App.Settings.Prop.CustomShiftLockIcon);

        public Visibility RemoveShiftLockIconVisibility => VisibleWhenSet(App.Settings.Prop.CustomShiftLockIcon);

        public ICommand ChooseDeathSoundCommand => new RelayCommand(ChooseDeathSound);

        public ICommand RemoveDeathSoundCommand => new RelayCommand(() => ClearDeathSound());

        public ICommand ChooseCustomCursorCommand => new RelayCommand(ChooseCustomCursor);

        public ICommand RemoveCustomCursorCommand => new RelayCommand(() => ClearCustomCursor());

        public ICommand ChooseShiftLockIconCommand => new RelayCommand(ChooseShiftLockIcon);

        public ICommand RemoveShiftLockIconCommand => new RelayCommand(() => ClearShiftLockIcon());

        private static string DescribePath(string path) =>
            String.IsNullOrWhiteSpace(path) ? Strings.Menu_Mods_Presets_NotSet : path;

        private static Visibility VisibleWhenSet(string path) =>
            String.IsNullOrWhiteSpace(path) ? Visibility.Collapsed : Visibility.Visible;

        private static Visibility VisibleWhenUnset(string path) =>
            String.IsNullOrWhiteSpace(path) ? Visibility.Visible : Visibility.Collapsed;

        private string? PickFile(string filter)
        {
            var dialog = new OpenFileDialog { Filter = filter };

            if (dialog.ShowDialog() != true)
                return null;

            return File.Exists(dialog.FileName) ? dialog.FileName : null;
        }

        private void ChooseDeathSound()
        {
            string? path = PickFile($"{Strings.Menu_Mods_SoundFiles}|*.mp3;*.ogg;*.wav");

            if (path is null)
                return;

            App.Settings.Prop.CustomDeathSound = path;
            DeathSoundTask.NewState = path;

            OnCustomModsChanged();
        }

        private void ClearDeathSound()
        {
            App.Settings.Prop.CustomDeathSound = "";
            DeathSoundTask.NewState = "";

            OnCustomModsChanged();
        }

        private void ChooseCustomCursor()
        {
            string? path = PickFile($"{Strings.Menu_Mods_ImageFiles}|*.png");

            if (path is null)
                return;

            // A preset cursor and a custom cursor write the same two files.
            // Resetting the preset here (rather than queueing Default) keeps the
            // dropdown honest without queueing a task that deletes the files
            // this one is about to write.
            CursorTypeTask.OriginalState = Enums.CursorType.Default;

            App.Settings.Prop.CustomCursor = path;
            CursorFileTask.NewState = path;

            OnPropertyChanged(nameof(CursorTypeTask));
            OnCustomModsChanged();
        }

        private void ClearCustomCursor()
        {
            App.Settings.Prop.CustomCursor = "";
            CursorFileTask.NewState = "";

            OnCustomModsChanged();
        }

        private void ChooseShiftLockIcon()
        {
            string? path = PickFile($"{Strings.Menu_Mods_ImageFiles}|*.png");

            if (path is null)
                return;

            App.Settings.Prop.CustomShiftLockIcon = path;
            ShiftLockTask.NewState = path;

            OnCustomModsChanged();
        }

        private void ClearShiftLockIcon()
        {
            App.Settings.Prop.CustomShiftLockIcon = "";
            ShiftLockTask.NewState = "";

            OnCustomModsChanged();
        }

        private void OnCustomModsChanged()
        {
            OnPropertyChanged(nameof(DeathSoundName));
            OnPropertyChanged(nameof(CustomCursorName));
            OnPropertyChanged(nameof(ShiftLockIconName));
            OnPropertyChanged(nameof(ChooseDeathSoundVisibility));
            OnPropertyChanged(nameof(RemoveDeathSoundVisibility));
            OnPropertyChanged(nameof(ChooseCustomCursorVisibility));
            OnPropertyChanged(nameof(RemoveCustomCursorVisibility));
            OnPropertyChanged(nameof(ChooseShiftLockIconVisibility));
            OnPropertyChanged(nameof(RemoveShiftLockIconVisibility));
        }

        public Visibility ChooseCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Collapsed : Visibility.Visible;

        public Visibility DeleteCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ManageCustomFontCommand => new RelayCommand(ManageCustomFont);

        public ICommand OpenCompatSettingsCommand => new RelayCommand(OpenCompatSettings);

        public ModPresetTask OldAvatarBackgroundTask { get; } = new("OldAvatarBackground", @"ExtraContent\places\Mobile.rbxl", "OldAvatarBackground.rbxl");

        public ModPresetTask OldCharacterSoundsTask { get; } = new("OldCharacterSounds", new()
        {
            { @"content\sounds\action_footsteps_plastic.mp3", "Sounds.OldWalk.mp3"  },
            { @"content\sounds\action_jump.mp3",              "Sounds.OldJump.mp3"  },
            { @"content\sounds\action_get_up.mp3",            "Sounds.OldGetUp.mp3" },
            { @"content\sounds\action_falling.mp3",           "Sounds.Empty.mp3"    },
            { @"content\sounds\action_jump_land.mp3",         "Sounds.Empty.mp3"    },
            { @"content\sounds\action_swim.mp3",              "Sounds.Empty.mp3"    },
            { @"content\sounds\impact_water.mp3",             "Sounds.Empty.mp3"    }
        });

        public EmojiModPresetTask EmojiFontTask { get; } = new();

        public EnumModPresetTask<Enums.CursorType> CursorTypeTask { get; } = new("CursorType", new()
        {
            {
                Enums.CursorType.From2006, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.From2006.ArrowCursor.png"    },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.From2006.ArrowFarCursor.png" }
                }
            },
            {
                Enums.CursorType.From2013, new()
                {
                    { @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png",    "Cursor.From2013.ArrowCursor.png"    },
                    { @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", "Cursor.From2013.ArrowFarCursor.png" }
                }
            }
        });

        public FontModPresetTask TextFontTask { get; } = new();

        private void OpenCompatSettings()
        {
            string path = new RobloxPlayerData().ExecutablePath;

            if (File.Exists(path))
                PInvoke.SHObjectProperties(HWND.Null, SHOP_TYPE.SHOP_FILEPATH, path, "Compatibility");
            else
                Frontend.ShowMessageBox(Strings.Common_RobloxNotInstalled, MessageBoxImage.Error);

        }
    }
}
