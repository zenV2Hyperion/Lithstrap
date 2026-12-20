using Bloxstrap.Models.SettingTasks.Base;
using Bloxstrap.Utility;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Generates or imports the skybox faces into the mod overlay. Both the
    /// preset and the custom image belong to the same mod, so they share one task
    /// and one change check: either changing marks the task dirty on save.
    /// </summary>
    public class SkyboxTask : BaseTask
    {
        private const string LOG_IDENT = "SkyboxTask";

        private string _originalPreset;
        private string _originalImage;
        private string _newPreset;
        private string _newImage;

        public SkyboxTask(string preset, string image) : base("ModPreset", "Skybox")
        {
            _originalPreset = Normalize(preset);
            _newPreset = _originalPreset;
            _originalImage = image ?? "";
            _newImage = _originalImage;
        }

        public string Preset
        {
            get => _newPreset;
            set
            {
                string normalized = Normalize(value);

                if (_newPreset == normalized)
                    return;

                _newPreset = normalized;
                Queue();
            }
        }

        public string ImagePath
        {
            get => _newImage;
            set
            {
                value ??= "";

                if (_newImage == value)
                    return;

                _newImage = value;
                Queue();
            }
        }

        public override bool Changed => _newPreset != _originalPreset || _newImage != _originalImage;

        private static string Normalize(string? preset)
        {
            if (String.IsNullOrWhiteSpace(preset))
                return SkyboxGenerator.OffPreset;

            string value = preset.Trim().ToLowerInvariant();

            return value == SkyboxGenerator.CustomPreset || value == SkyboxGenerator.OffPreset
                || SkyboxGenerator.Presets.Any(item => item.Id == value)
                ? value
                : SkyboxGenerator.OffPreset;
        }

        private void Queue()
        {
            if (Changed)
                App.PendingSettingTasks[Name] = this;
            else
                App.PendingSettingTasks.Remove(Name);
        }

        public override void Execute()
        {
            IReadOnlyDictionary<string, byte[]> desired = new Dictionary<string, byte[]>();

            try
            {
                if (_newPreset == SkyboxGenerator.CustomPreset)
                {
                    if (String.IsNullOrWhiteSpace(_newImage) || !File.Exists(_newImage))
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Custom skybox image is missing; clearing the skybox");
                    }
                    else
                    {
                        desired = SkyboxGenerator.RenderFromPanorama(_newImage);
                    }
                }
                else if (_newPreset != SkyboxGenerator.OffPreset)
                {
                    desired = SkyboxGenerator.RenderPreset(_newPreset);
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not build skybox '{_newPreset}'");
                App.Logger.WriteException(LOG_IDENT, ex);
                desired = new Dictionary<string, byte[]>();
            }

            foreach (string face in SkyboxGenerator.FaceFileNames)
            {
                string target = SkyboxGenerator.OverlayTarget(face);
                string fullPath = Path.Combine(Paths.Modifications, target);

                try
                {
                    if (desired.TryGetValue(face, out byte[]? bytes))
                    {
                        if (File.Exists(fullPath)
                            && new FileInfo(fullPath).Length == bytes.Length
                            && File.ReadAllBytes(fullPath).AsSpan().SequenceEqual(bytes))
                            continue;

                        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                        Filesystem.AssertReadOnly(fullPath);
                        File.WriteAllBytes(fullPath, bytes);
                    }
                    else if (File.Exists(fullPath))
                    {
                        Filesystem.AssertReadOnly(fullPath);
                        File.Delete(fullPath);
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to apply skybox face {fullPath}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            _originalPreset = _newPreset;
            _originalImage = _newImage;
        }
    }
}
