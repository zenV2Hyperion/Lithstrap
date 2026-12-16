using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Microsoft.Win32;

using Bloxstrap.Utility;

using DrawingColor = System.Drawing.Color;
using Forms = System.Windows.Forms;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for EmotesPage.xaml
    /// </summary>
    public partial class EmotesPage
    {
        private readonly IReadOnlyList<EmoteWheelPreset> _presets = EmoteWheelPresets.All;

        private EmoteWheelSettings _settings = new();

        private EmoteImagePlacement _centerImage = new();

        private EmoteImagePlacement _backgroundImage = new();

        private CancellationTokenSource? _generateCts;

        private bool _loading;

        private bool _initialized;

        private bool _generating;

        private bool _previewRunning;

        private bool _previewPending;

        private Point? _dragStart;

        private double _dragOffsetX;

        private double _dragOffsetY;

        public EmotesPage()
        {
            InitializeComponent();
            PresetBox.ItemsSource = _presets;
            PresetBox.DisplayMemberPath = nameof(EmoteWheelPreset.DisplayName);
        }

        private EmoteImagePlacement Target => TargetPicker.SelectedIndex == 1 ? _backgroundImage : _centerImage;

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_initialized)
            {
                _initialized = true;
                LoadSavedSettings();
            }

            SchedulePreview();
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _previewPending = false;
            _generateCts?.Cancel();

            if (_initialized && !_generating)
            {
                try
                {
                    EmoteWheelGenerator.SaveSettings(ReadSettings());
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine("EmotesPage::Page_Unloaded", "Could not save emote wheel settings: " + ex.Message);
                }
            }
        }

        private void LoadSavedSettings()
        {
            _settings = EmoteWheelGenerator.LoadSettings();
            ApplySettings(_settings);
            UpdateApplyState();
        }

        private void ApplySettings(EmoteWheelSettings settings)
        {
            bool wasLoading = _loading;
            _loading = true;

            try
            {
                CenterBox.Text = settings.CenterColor;
                CenterEndBox.Text = settings.CenterColorEnd ?? "";
                LineBox.Text = settings.LineColor;
                BackgroundBox.Text = settings.BackgroundColor;
                GlowBox.Text = settings.GlowColor;
                GlowEndBox.Text = settings.GlowColorEnd ?? "";
                MarkerBox.Text = settings.MarkerColor;
                IconBox.Text = settings.IconColor;
                BackgroundOpacitySlider.Value = Math.Round(Math.Clamp(settings.BackgroundOpacity, 0.0, 1.0) * 100.0);
                WheelOpacitySlider.Value = Math.Round(Math.Clamp(settings.WheelOpacity, 0.1, 1.0) * 100.0);
                EditorToggle.IsChecked = settings.RecolorEditor;
                IconsToggle.IsChecked = settings.RecolorIcons;
                _centerImage = CopyPlacement(settings.CenterImage);
                _backgroundImage = CopyPlacement(settings.BackgroundImage);
                PresetBox.SelectedItem = _presets.FirstOrDefault(
                    preset => string.Equals(preset.Key, settings.PresetName, StringComparison.OrdinalIgnoreCase)
                );
            }
            finally
            {
                _loading = wasLoading;
            }

            UpdateSliderTexts();
            UpdateSwatches();
            UpdateImageLabels();
            LoadTarget();
        }

        private static EmoteImagePlacement CopyPlacement(EmoteImagePlacement? source) =>
            source == null
                ? new EmoteImagePlacement()
                : new EmoteImagePlacement
                {
                    Path = source.Path,
                    Scale = double.IsFinite(source.Scale) ? Math.Clamp(source.Scale, 0.1, 5.0) : 1.0,
                    OffsetX = double.IsFinite(source.OffsetX) ? Math.Clamp(source.OffsetX, -1.0, 1.0) : 0.0,
                    OffsetY = double.IsFinite(source.OffsetY) ? Math.Clamp(source.OffsetY, -1.0, 1.0) : 0.0,
                    Rotation = double.IsFinite(source.Rotation) ? Math.Clamp(source.Rotation, -180.0, 180.0) : 0.0,
                    Opacity = double.IsFinite(source.Opacity) ? Math.Clamp(source.Opacity, 0.0, 1.0) : 1.0
                };

        private EmoteWheelSettings ReadSettings()
        {
            List<string> generated = _settings.GeneratedFiles != null
                ? new List<string>(_settings.GeneratedFiles)
                : new List<string>();

            return new EmoteWheelSettings
            {
                CenterColor = CenterBox.Text.Trim(),
                CenterColorEnd = string.IsNullOrWhiteSpace(CenterEndBox.Text) ? null : CenterEndBox.Text.Trim(),
                LineColor = LineBox.Text.Trim(),
                BackgroundColor = BackgroundBox.Text.Trim(),
                BackgroundOpacity = BackgroundOpacitySlider.Value / 100.0,
                GlowColor = GlowBox.Text.Trim(),
                GlowColorEnd = string.IsNullOrWhiteSpace(GlowEndBox.Text) ? null : GlowEndBox.Text.Trim(),
                MarkerColor = MarkerBox.Text.Trim(),
                WheelOpacity = WheelOpacitySlider.Value / 100.0,
                RecolorEditor = EditorToggle.IsChecked == true,
                RecolorIcons = IconsToggle.IsChecked == true,
                IconColor = IconBox.Text.Trim(),
                CenterImage = CopyPlacement(_centerImage),
                BackgroundImage = CopyPlacement(_backgroundImage),
                PresetName = (PresetBox.SelectedItem as EmoteWheelPreset)?.Key,
                ModName = string.IsNullOrWhiteSpace(_settings.ModName) ? "Emote wheel" : _settings.ModName,
                RobloxVersion = _settings.RobloxVersion,
                GeneratedUtc = _settings.GeneratedUtc,
                GeneratedFiles = generated
            };
        }

        private void UpdateApplyState()
        {
            if (_settings.IsApplied)
            {
                RemoveButton.Visibility = Visibility.Visible;
                ApplyButton.Content = Strings.Menu_Emotes_Apply_Regenerate;

                if (_settings.GeneratedUtc != default)
                {
                    StatusText.Text = string.Format(
                        CultureInfo.CurrentCulture,
                        Strings.Menu_Emotes_Apply_LastApplied,
                        _settings.GeneratedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
                    );
                    return;
                }
            }
            else
            {
                RemoveButton.Visibility = Visibility.Collapsed;
                ApplyButton.Content = Strings.Menu_Emotes_Apply_Apply;
            }

            StatusText.Text = Strings.Menu_Emotes_Apply_Ready;
        }

        private void LoadTarget()
        {
            bool wasLoading = _loading;
            _loading = true;

            try
            {
                EmoteImagePlacement target = Target;
                SizeSlider.Value = Math.Round(target.Scale * 100.0);
                RotationSlider.Value = Math.Round(target.Rotation);
                ImageOpacitySlider.Value = Math.Round(target.Opacity * 100.0);
            }
            finally
            {
                _loading = wasLoading;
            }

            UpdateSliderTexts();
        }

        private void UpdateSliderTexts()
        {
            BackgroundOpacitySliderText.Text = Math.Round(BackgroundOpacitySlider.Value) + "%";
            WheelOpacitySliderText.Text = Math.Round(WheelOpacitySlider.Value) + "%";
            SizeSliderText.Text = Math.Round(SizeSlider.Value) + "%";
            RotationSliderText.Text = Math.Round(RotationSlider.Value) + "°";
            ImageOpacitySliderText.Text = Math.Round(ImageOpacitySlider.Value) + "%";
        }

        private void UpdateSwatches()
        {
            SetSwatch(CenterSwatch, CenterBox.Text);
            SetSwatch(CenterEndSwatch, CenterEndBox.Text);
            SetSwatch(LineSwatch, LineBox.Text);
            SetSwatch(BackgroundSwatch, BackgroundBox.Text);
            SetSwatch(GlowSwatch, GlowBox.Text);
            SetSwatch(GlowEndSwatch, GlowEndBox.Text);
            SetSwatch(MarkerSwatch, MarkerBox.Text);
            SetSwatch(IconSwatch, IconBox.Text);
            bool icons = IconsToggle.IsChecked == true;
            IconBox.IsEnabled = icons;
            IconSwatch.IsEnabled = icons;
            IconSwatch.Opacity = icons ? 1.0 : 0.4;
        }

        private static void SetSwatch(Border swatch, string text) =>
            swatch.Background = EmoteWheelGenerator.TryParseColor(text, out Color color)
                ? new SolidColorBrush(color)
                : Brushes.Transparent;

        private void UpdateImageLabels()
        {
            bool hasCenter = !string.IsNullOrWhiteSpace(_centerImage.Path);
            bool hasBackground = !string.IsNullOrWhiteSpace(_backgroundImage.Path);
            CenterImageText.Text = DescribeImage(_centerImage.Path);
            BackgroundImageText.Text = DescribeImage(_backgroundImage.Path);
            ClearCenterButton.Visibility = hasCenter ? Visibility.Visible : Visibility.Collapsed;
            ClearBackgroundButton.Visibility = hasBackground ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string DescribeImage(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return Strings.Menu_Emotes_Picture_None;

            try
            {
                string full = Path.GetFullPath(path);
                string root = Path.GetFullPath(EmoteWheelGenerator.Root).TrimEnd(Path.DirectorySeparatorChar);

                if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return Strings.Menu_Emotes_Picture_Custom;
            }
            catch
            {
                // Fall back to the file name.
            }

            return Path.GetFileName(path);
        }

        private void Input_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized || _loading)
                return;

            UpdateSwatches();
            SchedulePreview();
        }

        private void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized || _loading)
                return;

            if (ReferenceEquals(sender, SizeSlider))
            {
                Target.Scale = SizeSlider.Value / 100.0;
            }
            else if (ReferenceEquals(sender, RotationSlider))
            {
                Target.Rotation = RotationSlider.Value;
            }
            else if (ReferenceEquals(sender, ImageOpacitySlider))
            {
                Target.Opacity = ImageOpacitySlider.Value / 100.0;
            }

            UpdateSliderTexts();
            SchedulePreview();
        }

        private void Target_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!IsInitialized)
                return;

            LoadTarget();
        }

        private void Preset_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!IsInitialized || _loading)
                return;

            if (PresetBox.SelectedItem is not EmoteWheelPreset preset)
                return;

            bool wasLoading = _loading;
            _loading = true;

            try
            {
                CenterBox.Text = preset.CenterColor;
                CenterEndBox.Text = preset.CenterColorEnd ?? "";
                LineBox.Text = preset.LineColor;
                BackgroundBox.Text = preset.BackgroundColor;
                GlowBox.Text = preset.GlowColor;
                GlowEndBox.Text = preset.GlowColorEnd ?? "";
                MarkerBox.Text = preset.MarkerColor;
                IconBox.Text = preset.IconColor;
                BackgroundOpacitySlider.Value = Math.Round(preset.BackgroundOpacity * 100.0);
                WheelOpacitySlider.Value = Math.Round(preset.WheelOpacity * 100.0);
            }
            finally
            {
                _loading = wasLoading;
            }

            UpdateSliderTexts();
            UpdateSwatches();
            SchedulePreview();
        }

        private void Swatch_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: TextBox box } || !box.IsEnabled)
                return;

            e.Handled = true;

            if (!EmoteWheelGenerator.TryParseColor(box.Text, out Color initial))
                initial = Colors.White;

            using Forms.ColorDialog dialog = new()
            {
                FullOpen = true,
                AllowFullOpen = true,
                AnyColor = true,
                Color = DrawingColor.FromArgb(initial.R, initial.G, initial.B)
            };

            if (dialog.ShowDialog() != Forms.DialogResult.OK)
                return;

            DrawingColor picked = dialog.Color;
            box.Text =
                "#"
                + picked.R.ToString("X2", CultureInfo.InvariantCulture)
                + picked.G.ToString("X2", CultureInfo.InvariantCulture)
                + picked.B.ToString("X2", CultureInfo.InvariantCulture);
        }

        private void ChooseImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new()
            {
                Filter = Strings.Menu_Emotes_Picture_FileFilter + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
                Multiselect = false
            };

            if (dialog.ShowDialog() != true)
                return;

            bool background = ReferenceEquals(sender, ChooseBackgroundButton);
            EmoteImagePlacement placement = background ? _backgroundImage : _centerImage;
            placement.Path = dialog.FileName;
            TargetPicker.SelectedIndex = background ? 1 : 0;
            LoadTarget();
            UpdateImageLabels();
            SchedulePreview();
        }

        private void ClearImage_Click(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, ClearBackgroundButton))
                _backgroundImage.Path = null;
            else
                _centerImage.Path = null;

            UpdateImageLabels();
            SchedulePreview();
        }

        private void ResetPosition_Click(object sender, RoutedEventArgs e)
        {
            EmoteImagePlacement target = Target;
            target.OffsetX = 0;
            target.OffsetY = 0;
            target.Scale = 1.0;
            target.Rotation = 0;
            LoadTarget();
            SchedulePreview();
        }

        private void Preview_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_generating || AfterImage.ActualWidth <= 0)
                return;

            _dragStart = e.GetPosition(AfterImage);
            _dragOffsetX = Target.OffsetX;
            _dragOffsetY = Target.OffsetY;
            AfterImage.CaptureMouse();
            e.Handled = true;
        }

        private void Preview_MouseMove(object sender, MouseEventArgs e)
        {
            if (_dragStart is not Point start || e.LeftButton != MouseButtonState.Pressed)
                return;

            Point now = e.GetPosition(AfterImage);
            double side = Math.Max(1.0, Math.Min(AfterImage.ActualWidth, AfterImage.ActualHeight));
            EmoteImagePlacement target = Target;
            target.OffsetX = Math.Clamp(_dragOffsetX + (now.X - start.X) / side, -1.0, 1.0);
            target.OffsetY = Math.Clamp(_dragOffsetY + (now.Y - start.Y) / side, -1.0, 1.0);
            SchedulePreview();
        }

        private void Preview_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragStart == null)
                return;

            _dragStart = null;
            AfterImage.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void Preview_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_generating)
                return;

            SizeSlider.Value = Math.Clamp(SizeSlider.Value + (e.Delta > 0 ? 5 : -5), SizeSlider.Minimum, SizeSlider.Maximum);
            e.Handled = true;
        }

        private void SchedulePreview()
        {
            if (_previewRunning)
            {
                _previewPending = true;
                return;
            }

            _ = RenderPreviewAsync();
        }

        private async Task RenderPreviewAsync()
        {
            const string LOG_IDENT = "EmotesPage::RenderPreviewAsync";

            EmoteWheelSettings settings = ReadSettings();
            string? problem = EmoteWheelGenerator.Validate(settings);

            if (problem != null)
            {
                PreviewNote.Text = problem;
                return;
            }

            _previewRunning = true;
            bool first = AfterImage.Source == null;

            if (first)
                PreviewRing.Visibility = Visibility.Visible;

            (BitmapSource Before, BitmapSource After)? preview = null;

            try
            {
                preview = await Task.Run(() => EmoteWheelGenerator.RenderPreview(settings));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "The preview could not be rendered: " + ex.Message);
            }
            finally
            {
                _previewRunning = false;
                PreviewRing.Visibility = Visibility.Collapsed;
            }

            if (!IsLoaded)
            {
                _previewPending = false;
                return;
            }

            if (preview is (BitmapSource before, BitmapSource after))
            {
                if (!ReferenceEquals(BeforeImage.Source, before))
                    BeforeImage.Source = before;

                AfterImage.Source = after;
                PreviewNote.Text = Strings.Menu_Emotes_Preview_Hint;
            }
            else if (!_previewPending)
            {
                BeforeImage.Source = null;
                AfterImage.Source = null;
                PreviewNote.Text = Strings.Menu_Emotes_Preview_NoTextures;
            }

            if (_previewPending)
            {
                _previewPending = false;
                SchedulePreview();
            }
        }

        private async void Apply_Click(object sender, RoutedEventArgs e)
        {
            const string LOG_IDENT = "EmotesPage::Apply_Click";

            if (_generating)
                return;

            EmoteWheelSettings settings = ReadSettings();
            string? problem = EmoteWheelGenerator.Validate(settings);

            if (problem != null)
            {
                StatusText.Text = problem;
                return;
            }

            _generating = true;
            _generateCts?.Dispose();
            _generateCts = new CancellationTokenSource();
            CancellationToken token = _generateCts.Token;
            SetToolsEnabled(false);
            CancelButton.Visibility = Visibility.Visible;
            GenerateProgress.Visibility = Visibility.Visible;
            GenerateProgress.IsIndeterminate = false;
            GenerateProgress.Value = 0;
            StatusText.Text = Strings.Menu_Emotes_Apply_Applying;
            Progress<double> progress = new(OnProgress);

            try
            {
                int written = await EmoteWheelGenerator.GenerateAsync(settings, progress, token);
                _settings = settings;
                _centerImage = CopyPlacement(settings.CenterImage);
                _backgroundImage = CopyPlacement(settings.BackgroundImage);
                UpdateImageLabels();
                StatusText.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.Menu_Emotes_Apply_Applied,
                    written.ToString("N0", CultureInfo.CurrentCulture)
                );
                ApplyButton.Content = Strings.Menu_Emotes_Apply_Regenerate;
                RemoveButton.Visibility = Visibility.Visible;
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = Strings.Menu_Emotes_Apply_Cancelled;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Generation failed: " + ex.Message);
                StatusText.Text = string.Format(CultureInfo.CurrentCulture, Strings.Menu_Emotes_Apply_Failed, ex.Message);
            }
            finally
            {
                _generating = false;
                SetToolsEnabled(true);
                CancelButton.Visibility = Visibility.Collapsed;
                GenerateProgress.Visibility = Visibility.Collapsed;
                GenerateProgress.IsIndeterminate = false;
            }
        }

        private void OnProgress(double value)
        {
            GenerateProgress.Visibility = Visibility.Visible;
            GenerateProgress.IsIndeterminate = false;
            GenerateProgress.Value = value;
            StatusText.Text = Strings.Menu_Emotes_Apply_Applying;
        }

        private async void Remove_Click(object sender, RoutedEventArgs e)
        {
            const string LOG_IDENT = "EmotesPage::Remove_Click";

            if (_generating)
                return;

            EmoteWheelSettings settings = ReadSettings();

            if (!settings.IsApplied)
                return;

            _generating = true;
            SetToolsEnabled(false);

            try
            {
                await EmoteWheelGenerator.RemoveAsync(settings, CancellationToken.None);
                _settings = settings;
                StatusText.Text = Strings.Menu_Emotes_Apply_Removed;
                RemoveButton.Visibility = Visibility.Collapsed;
                ApplyButton.Content = Strings.Menu_Emotes_Apply_Apply;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "The emote theme could not be removed: " + ex.Message);
                StatusText.Text = string.Format(CultureInfo.CurrentCulture, Strings.Menu_Emotes_Apply_Failed, ex.Message);
            }
            finally
            {
                _generating = false;
                SetToolsEnabled(true);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => _generateCts?.Cancel();

        private void SetToolsEnabled(bool enabled)
        {
            ApplyButton.IsEnabled = enabled;
            RemoveButton.IsEnabled = enabled;
            ResetButton.IsEnabled = enabled;
            RandomizeButton.IsEnabled = enabled;
            ChooseCenterButton.IsEnabled = enabled;
            ChooseBackgroundButton.IsEnabled = enabled;
            ClearCenterButton.IsEnabled = enabled;
            ClearBackgroundButton.IsEnabled = enabled;
        }

        private void Randomize_Click(object sender, RoutedEventArgs e)
        {
            double hue = Random.Shared.NextDouble() * 360.0;
            double accent = (hue + 20.0 + Random.Shared.NextDouble() * 60.0) % 360.0;

            bool wasLoading = _loading;
            _loading = true;

            try
            {
                CenterBox.Text = FromHsv(hue, 0.8, 0.25);
                CenterEndBox.Text = Random.Shared.Next(2) == 0 ? "" : FromHsv(accent, 0.8, 0.35);
                LineBox.Text = FromHsv(hue, 0.6, 1.0);
                BackgroundBox.Text = FromHsv(hue, 0.8, 0.12);
                GlowBox.Text = FromHsv(accent, 0.75, 1.0);
                GlowEndBox.Text = "";
                MarkerBox.Text = FromHsv(accent, 0.3, 1.0);
                IconBox.Text = LineBox.Text;
                PresetBox.SelectedItem = null;
            }
            finally
            {
                _loading = wasLoading;
            }

            UpdateSwatches();
            SchedulePreview();
        }

        private static string FromHsv(double hue, double saturation, double value)
        {
            double chroma = value * saturation;
            double x = chroma * (1 - Math.Abs(hue / 60.0 % 2 - 1));
            double m = value - chroma;
            (double r, double g, double b) = (hue % 360) switch
            {
                < 60 => (chroma, x, 0.0),
                < 120 => (x, chroma, 0.0),
                < 180 => (0.0, chroma, x),
                < 240 => (0.0, x, chroma),
                < 300 => (x, 0.0, chroma),
                _ => (chroma, 0.0, x)
            };

            return "#"
                + ((byte)Math.Round((r + m) * 255)).ToString("X2", CultureInfo.InvariantCulture)
                + ((byte)Math.Round((g + m) * 255)).ToString("X2", CultureInfo.InvariantCulture)
                + ((byte)Math.Round((b + m) * 255)).ToString("X2", CultureInfo.InvariantCulture);
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            EmoteWheelSettings defaults = new();
            bool wasLoading = _loading;
            _loading = true;

            try
            {
                CenterBox.Text = defaults.CenterColor;
                CenterEndBox.Text = defaults.CenterColorEnd ?? "";
                LineBox.Text = defaults.LineColor;
                BackgroundBox.Text = defaults.BackgroundColor;
                GlowBox.Text = defaults.GlowColor;
                GlowEndBox.Text = defaults.GlowColorEnd ?? "";
                MarkerBox.Text = defaults.MarkerColor;
                IconBox.Text = defaults.IconColor;
                BackgroundOpacitySlider.Value = Math.Round(defaults.BackgroundOpacity * 100.0);
                WheelOpacitySlider.Value = Math.Round(defaults.WheelOpacity * 100.0);
                EditorToggle.IsChecked = defaults.RecolorEditor;
                IconsToggle.IsChecked = defaults.RecolorIcons;
                PresetBox.SelectedItem = _presets.FirstOrDefault(
                    preset => string.Equals(preset.Key, defaults.PresetName, StringComparison.OrdinalIgnoreCase)
                );
            }
            finally
            {
                _loading = wasLoading;
            }

            UpdateSliderTexts();
            UpdateSwatches();
            SchedulePreview();
        }
    }
}
