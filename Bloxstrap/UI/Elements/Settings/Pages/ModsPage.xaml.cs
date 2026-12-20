using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

using Microsoft.Win32;

using Bloxstrap.UI.ViewModels.Settings;
using Bloxstrap.Utility;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ModsPage.xaml
    /// </summary>
    public partial class ModsPage
    {
        private bool _spriteReady;

        public ModsPage()
        {
            DataContext = new ModsViewModel();
            InitializeComponent();

            SpritePresetBox.ItemsSource = SpriteSheetGenerator.Presets;
            SpritePresetBox.SelectedIndex = 0;

            _spriteReady = true;
            UpdateSpritePreview();
        }

        private SpriteSheetOptions ReadSpriteOptions()
        {
            SpriteSheetPreset preset = SpritePresetBox.SelectedItem as SpriteSheetPreset
                ?? SpriteSheetGenerator.Presets[0];

            return new SpriteSheetOptions
            {
                Preset = preset.Id,
                CellSize = (int)Math.Round(SpriteCellSize.Value),
                Columns = (int)Math.Round(SpriteColumns.Value),
                Rows = (int)Math.Round(SpriteRows.Value),
                Padding = (int)Math.Round(SpritePadding.Value),
                ShapeScale = (int)Math.Round(SpriteScale.Value),
                FillColor = SpriteFillBox.Text,
                AccentColor = SpriteAccentBox.Text,
                OutlineColor = SpriteOutlineBox.Text,
                OutlineThickness = (int)Math.Round(SpriteOutlineThickness.Value),
                TransparentBackground = SpriteTransparentToggle.IsChecked == true,
                BackgroundColor = SpriteBackgroundBox.Text
            };
        }

        private void UpdateSpritePreview()
        {
            if (!_spriteReady)
                return;

            try
            {
                byte[] bytes = SpriteSheetGenerator.Render(ReadSpriteOptions());
                SpritePreviewImage.Source = ToImage(bytes);
                SpriteStatusText.Text = "";
            }
            catch (Exception)
            {
                SpritePreviewImage.Source = null;
                SpriteStatusText.Text = Strings.Menu_Mods_ModGenerator_Error;
            }
        }

        private static BitmapSource ToImage(byte[] bytes)
        {
            using MemoryStream stream = new(bytes);
            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        private void SpriteControl_Changed(object sender, RoutedEventArgs e)
        {
            if (!_spriteReady)
                return;

            UpdateSpritePreview();
        }

        private void SpriteSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_spriteReady || SpriteCellSizeText is null || SpriteColumnsText is null
                || SpriteRowsText is null || SpritePaddingText is null || SpriteScaleText is null
                || SpriteOutlineThicknessText is null)
                return;

            SpriteCellSizeText.Text = ((int)Math.Round(SpriteCellSize.Value)).ToString();
            SpriteColumnsText.Text = ((int)Math.Round(SpriteColumns.Value)).ToString();
            SpriteRowsText.Text = ((int)Math.Round(SpriteRows.Value)).ToString();
            SpritePaddingText.Text = ((int)Math.Round(SpritePadding.Value)).ToString();
            SpriteScaleText.Text = $"{((int)Math.Round(SpriteScale.Value))}%";
            SpriteOutlineThicknessText.Text = ((int)Math.Round(SpriteOutlineThickness.Value)).ToString();

            UpdateSpritePreview();
        }

        private void SpriteText_Changed(object sender, TextChangedEventArgs e)
        {
            UpdateSpritePreview();
        }

        private void SpriteToggle_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSpritePreview();
        }

        private void SpriteExport_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dialog = new()
            {
                Filter = $"{Strings.Menu_Mods_ImageFiles}|*.png",
                FileName = "sprites.png",
                DefaultExt = ".png"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                byte[] bytes = SpriteSheetGenerator.Render(ReadSpriteOptions());
                File.WriteAllBytes(dialog.FileName, bytes);
                SpriteStatusText.Text = $"{Strings.Menu_Mods_ModGenerator_Exported}: {dialog.FileName}";
            }
            catch (Exception)
            {
                SpriteStatusText.Text = Strings.Menu_Mods_ModGenerator_Error;
            }
        }
    }
}
