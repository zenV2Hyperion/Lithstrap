using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bloxstrap.Integrations
{
    public sealed class RobloxAppThemePreset
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string IconColor { get; init; } = "";
        public string AccentColor { get; init; } = "";
        public RobloxTheme? AppTheme { get; init; }
    }

    /// <summary>
    /// Applies Roblox app (LuaApp) colour and background customisations by
    /// writing files into the mod overlay. The bootstrapper copies the overlay
    /// into the Roblox version folder on launch, so nothing is patched in place.
    /// </summary>
    public static class RobloxAppTheming
    {
        private const string LOG_IDENT = "RobloxAppTheming";

        public const string DefaultThemeId = "default";
        public const string CustomThemeId = "custom";

        private const string BuilderIconsDir = @"ExtraContent\LuaPackages\Packages\_Index\BuilderIcons\BuilderIcons";
        private const string LuaAppDir = @"ExtraContent\textures\ui\LuaApp";

        private const string IconRegularRel = BuilderIconsDir + @"\Font\BuilderIcons-Regular.ttf";
        private const string IconFilledRel = BuilderIconsDir + @"\Font\BuilderIcons-Filled.ttf";

        private static readonly string[] AccentTextureFiles =
        {
            @"9-slice\gr-btn-blue-3px.png",
            @"9-slice\gr-btn-blue-3px@2x.png",
            @"9-slice\gr-btn-blue-3px@3x.png",
            @"9-slice\gr-loading-indicator.png",
            @"9-slice\gr-loading-indicator@2x.png",
            @"9-slice\gr-loading-indicator@3x.png",
            @"icons\ic-blue-dot.png",
            @"icons\ic-blue-dot@2x.png",
            @"icons\ic-blue-dot@3x.png"
        };

        public static IReadOnlyList<RobloxAppThemePreset> Presets { get; } = new[]
        {
            new RobloxAppThemePreset
            {
                Id = DefaultThemeId,
                Name = "Default"
            },
            new RobloxAppThemePreset
            {
                Id = "2016",
                Name = "2016 (Classic)",
                IconColor = "#FFFFFF",
                AccentColor = "#E2231A",
                AppTheme = RobloxTheme.Light
            },
            new RobloxAppThemePreset
            {
                Id = "2020",
                Name = "2020 (Roblox Blue)",
                IconColor = "#FFFFFF",
                AccentColor = "#00A2FF",
                AppTheme = RobloxTheme.Dark
            },
            new RobloxAppThemePreset
            {
                Id = "2024",
                Name = "2024 (Midnight)",
                IconColor = "#FFFFFF",
                AccentColor = "#335FFF",
                AppTheme = RobloxTheme.Dark
            },
            new RobloxAppThemePreset
            {
                Id = CustomThemeId,
                Name = "Custom"
            }
        };

        public static RobloxAppThemePreset GetPreset(string? id)
        {
            string key = String.IsNullOrWhiteSpace(id) ? DefaultThemeId : id.Trim();

            foreach (RobloxAppThemePreset preset in Presets)
            {
                if (String.Equals(preset.Id, key, StringComparison.OrdinalIgnoreCase))
                    return preset;
            }

            return Presets[0];
        }

        public static bool TryParseHex(string? value, out Color color)
        {
            color = Color.Empty;

            if (String.IsNullOrWhiteSpace(value))
                return false;

            string hex = value.Trim().TrimStart('#');

            if (hex.Length == 3)
                hex = String.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);

            if (hex.Length != 6
                || !Int32.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r)
                || !Int32.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g)
                || !Int32.TryParse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b))
                return false;

            color = Color.FromArgb(255, r, g, b);
            return true;
        }

        public static string NormalizeHex(string? value) =>
            TryParseHex(value, out Color color)
                ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
                : "";

        /// <summary>
        /// Rebuilds the Roblox app part of the mod overlay. Called before the
        /// bootstrapper copies the overlay into the version folder.
        /// </summary>
        public static void Apply(string versionDirectory)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(versionDirectory) || !Directory.Exists(versionDirectory))
                    return;

                Settings settings = App.Settings.Prop;
                RobloxAppThemePreset preset = GetPreset(settings.RobloxAppThemePreset);

                string iconColorHex;
                string accentColorHex;

                if (preset.Id == DefaultThemeId)
                {
                    iconColorHex = "";
                    accentColorHex = "";
                }
                else if (preset.Id == CustomThemeId)
                {
                    iconColorHex = settings.RobloxAppIconColor;
                    accentColorHex = settings.RobloxAppAccentColor;
                }
                else
                {
                    iconColorHex = preset.IconColor;
                    accentColorHex = preset.AccentColor;
                }

                var desired = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

                // Icon colour: inject a COLR/CPAL palette into the BuilderIcons
                // fonts. The overlay replaces the fonts at their original paths,
                // so the original font family manifest keeps working.
                if (TryParseHex(iconColorHex, out Color iconColor) && !IsWhite(iconColor))
                {
                    string? builderDir = FindInVersions(BuilderIconsDir, versionDirectory);

                    if (builderDir is not null)
                    {
                        string regularPath = Path.Combine(builderDir, "Font", "BuilderIcons-Regular.ttf");
                        string filledPath = Path.Combine(builderDir, "Font", "BuilderIcons-Filled.ttf");

                        byte[]? regular = ColorizeIconFont(regularPath, iconColor);
                        byte[]? filled = ColorizeIconFont(filledPath, iconColor);

                        if (regular is not null)
                            desired[IconRegularRel] = regular;

                        if (filled is not null)
                            desired[IconFilledRel] = filled;
                    }
                    else
                    {
                        App.Logger.WriteLine(LOG_IDENT, "BuilderIcons font folder not found, skipping icon colour");
                    }
                }

                string? luaAppDir = FindInVersions(LuaAppDir, versionDirectory);

                // Accent colour: recolour the flat blue button/loading/dot masks.
                if (luaAppDir is not null && TryParseHex(accentColorHex, out Color accentColor))
                {
                    foreach (string rel in AccentTextureFiles)
                    {
                        string source = Path.Combine(luaAppDir, rel);

                        if (!File.Exists(source))
                            continue;

                        byte[]? recolored = RecolorAccentTexture(source, accentColor);

                        if (recolored is not null)
                            desired[LuaAppDir + @"\" + rel] = recolored;
                    }
                }

                // Background image: replace the app's home background art with
                // a 1920x1080 JPEG encoded from the user's picture.
                string backgroundImage = settings.RobloxAppBackgroundImage;

                if (luaAppDir is not null
                    && !String.IsNullOrWhiteSpace(backgroundImage)
                    && File.Exists(backgroundImage))
                {
                    byte[]? jpeg = EncodeBackground(backgroundImage);

                    if (jpeg is not null)
                    {
                        foreach (string target in FindBackgroundTargets(luaAppDir))
                            desired[LuaAppDir + @"\" + target] = jpeg;
                    }
                    else
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"Failed to encode background image {backgroundImage}");
                    }
                }

                RemoveStaleOverlays(desired);

                foreach (var pair in desired)
                    WriteOverlay(pair.Key, pair.Value);

                App.Logger.WriteLine(LOG_IDENT, $"Overlay updated ({desired.Count} file(s))");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to update the Roblox app overlay");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static bool IsWhite(Color color) => color.R >= 250 && color.G >= 250 && color.B >= 250;

        private static void RemoveStaleOverlays(Dictionary<string, byte[]> desired)
        {
            DeleteOverlayIfUnwanted(IconRegularRel, desired);
            DeleteOverlayIfUnwanted(IconFilledRel, desired);

            foreach (string rel in AccentTextureFiles)
                DeleteOverlayIfUnwanted(LuaAppDir + @"\" + rel, desired);

            string backgroundOverlayDir = Path.Combine(Paths.Modifications, LuaAppDir, "graphic");

            if (!Directory.Exists(backgroundOverlayDir))
                return;

            foreach (string file in Directory.GetFiles(backgroundOverlayDir, "home_background*"))
            {
                string rel = LuaAppDir + @"\graphic\" + Path.GetFileName(file);

                if (!desired.ContainsKey(rel))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteException(LOG_IDENT, ex);
                    }
                }
            }
        }

        private static void DeleteOverlayIfUnwanted(string relativePath, Dictionary<string, byte[]> desired)
        {
            if (desired.ContainsKey(relativePath))
                return;

            string path = Path.Combine(Paths.Modifications, relativePath);

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static void WriteOverlay(string relativePath, byte[] data)
        {
            string path = Path.Combine(Paths.Modifications, relativePath);

            if (File.Exists(path))
            {
                try
                {
                    byte[] existing = File.ReadAllBytes(path);

                    if (existing.Length == data.Length && existing.AsSpan().SequenceEqual(data))
                        return;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, data);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to write overlay {relativePath}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static string? FindInVersions(string relativeDirectory, string versionDirectory)
        {
            string candidate = Path.Combine(versionDirectory, relativeDirectory);

            if (Directory.Exists(candidate))
                return candidate;

            try
            {
                if (!Directory.Exists(Paths.Versions))
                    return null;

                foreach (string dir in Directory.GetDirectories(Paths.Versions).OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    string other = Path.Combine(dir, relativeDirectory);

                    if (Directory.Exists(other))
                        return other;
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            return null;
        }

        private static List<string> FindBackgroundTargets(string luaAppDir)
        {
            var targets = new List<string>();
            string graphic = Path.Combine(luaAppDir, "graphic");

            if (!Directory.Exists(graphic))
                return targets;

            foreach (string file in Directory.GetFiles(graphic, "home_background*"))
            {
                string name = Path.GetFileName(file);

                if (name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    targets.Add(@"graphic\" + name);
            }

            return targets;
        }

        #region Background encoding

        private static byte[]? EncodeBackground(string sourcePath)
        {
            try
            {
                const int width = 1920;
                const int height = 1080;

                using Image source = Image.FromFile(sourcePath);
                using var destination = new Bitmap(width, height, PixelFormat.Format24bppRgb);

                using (Graphics graphics = Graphics.FromImage(destination))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;

                    // Cover-crop: fill 1920x1080 without stretching the picture.
                    double scale = Math.Max((double)width / source.Width, (double)height / source.Height);
                    int cropWidth = Math.Min(source.Width, (int)Math.Ceiling(width / scale));
                    int cropHeight = Math.Min(source.Height, (int)Math.Ceiling(height / scale));
                    int cropX = Math.Max(0, (source.Width - cropWidth) / 2);
                    int cropY = Math.Max(0, (source.Height - cropHeight) / 2);

                    graphics.DrawImage(
                        source,
                        new Rectangle(0, 0, width, height),
                        new Rectangle(cropX, cropY, cropWidth, cropHeight),
                        GraphicsUnit.Pixel);
                }

                using var stream = new MemoryStream();
                ImageCodecInfo? jpeg = ImageCodecInfo.GetImageEncoders()
                    .FirstOrDefault(e => e.FormatID == ImageFormat.Jpeg.Guid);

                if (jpeg is not null)
                {
                    using var parameters = new EncoderParameters(1);
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                    destination.Save(stream, jpeg, parameters);
                }
                else
                {
                    destination.Save(stream, ImageFormat.Jpeg);
                }

                return stream.ToArray();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to encode background from {sourcePath}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        #endregion

        #region Accent textures

        private static byte[]? RecolorAccentTexture(string sourcePath, Color accent)
        {
            try
            {
                using var source = new Bitmap(sourcePath);
                using var output = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);

                for (int y = 0; y < source.Height; y++)
                {
                    for (int x = 0; x < source.Width; x++)
                    {
                        Color pixel = source.GetPixel(x, y);

                        if (pixel.A == 0)
                            continue;

                        // These textures are monochrome accent masks, so recolour
                        // every non-transparent pixel and keep the alpha. This
                        // also stays correct if the loaded copy was already tinted
                        // by a previous launch.
                        output.SetPixel(x, y, Color.FromArgb(pixel.A, accent.R, accent.G, accent.B));
                    }
                }

                using var stream = new MemoryStream();
                output.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to recolour {sourcePath}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        #endregion

        #region Icon font colourisation

        private sealed class FontTable
        {
            public string Tag { get; }
            public byte[] Data { get; }

            public FontTable(string tag, byte[] data)
            {
                Tag = tag;
                Data = data;
            }
        }

        private static byte[]? ColorizeIconFont(string sourcePath, Color color)
        {
            try
            {
                if (!File.Exists(sourcePath))
                    return null;

                return InjectIconColor(File.ReadAllBytes(sourcePath), color);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to colourise {sourcePath}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        /// <summary>
        /// Adds COLR (version 0) and CPAL tables so every glyph renders in the
        /// chosen colour. Keeps all original tables and recalculates the sfnt
        /// table directory, table checksums and head checkSumAdjustment.
        /// </summary>
        private static byte[] InjectIconColor(byte[] fontData, Color color)
        {
            if (fontData.Length < 12)
                throw new InvalidDataException("Font file is too small");

            uint sfntVersion = ReadUInt32BE(fontData, 0);
            int numTables = ReadUInt16BE(fontData, 4);

            if (numTables <= 0 || 12 + numTables * 16 > fontData.Length)
                throw new InvalidDataException("Font table directory is invalid");

            var tables = new List<FontTable>(numTables);

            for (int i = 0; i < numTables; i++)
            {
                int entry = 12 + i * 16;
                string tag = Encoding.ASCII.GetString(fontData, entry, 4);
                uint offset = ReadUInt32BE(fontData, entry + 8);
                uint length = ReadUInt32BE(fontData, entry + 12);

                if ((long)offset + length > fontData.Length)
                    throw new InvalidDataException($"Font table {tag} is out of range");

                byte[] data = new byte[length];
                Buffer.BlockCopy(fontData, (int)offset, data, 0, (int)length);
                tables.Add(new FontTable(tag, data));
            }

            tables.RemoveAll(t => t.Tag == "COLR" || t.Tag == "CPAL");

            ushort glyphCount = 256;
            FontTable? maxp = tables.FirstOrDefault(t => t.Tag == "maxp");

            if (maxp is not null && maxp.Data.Length >= 6)
            {
                ushort count = ReadUInt16BE(maxp.Data, 4);

                if (count > 0)
                    glyphCount = count;
            }

            tables.Add(new FontTable("COLR", BuildColrTable(glyphCount)));
            tables.Add(new FontTable("CPAL", BuildCpalTable(color)));
            tables.Sort((a, b) => String.CompareOrdinal(a.Tag, b.Tag));

            int newNumTables = tables.Count;
            int entrySelector = 0;

            while ((1 << (entrySelector + 1)) <= newNumTables)
                entrySelector++;

            int searchRange = (1 << entrySelector) * 16;
            int rangeShift = newNumTables * 16 - searchRange;

            // Lay out the file so every table body starts on a 4-byte boundary.
            var offsets = new int[newNumTables];
            var tableData = new byte[newNumTables][];

            int cursor = Align4(12 + newNumTables * 16);

            for (int i = 0; i < newNumTables; i++)
            {
                FontTable table = tables[i];
                byte[] data = table.Data;

                if (table.Tag == "head")
                {
                    // head checkSumAdjustment must be zero while checksumming.
                    data = (byte[])data.Clone();

                    if (data.Length >= 12)
                        WriteUInt32BE(data, 8, 0);
                }

                tableData[i] = data;
                offsets[i] = cursor;
                cursor += Align4(data.Length);
            }

            byte[] output = new byte[cursor];
            WriteUInt32BE(output, 0, sfntVersion);
            WriteUInt16BE(output, 4, (ushort)newNumTables);
            WriteUInt16BE(output, 6, (ushort)searchRange);
            WriteUInt16BE(output, 8, (ushort)entrySelector);
            WriteUInt16BE(output, 10, (ushort)rangeShift);

            int headTableIndex = -1;

            for (int i = 0; i < newNumTables; i++)
            {
                byte[] data = tableData[i];
                int dirOffset = 12 + i * 16;

                Buffer.BlockCopy(Encoding.ASCII.GetBytes(tables[i].Tag), 0, output, dirOffset, 4);
                WriteUInt32BE(output, dirOffset + 4, ComputeTableChecksum(data, 0, data.Length));
                WriteUInt32BE(output, dirOffset + 8, (uint)offsets[i]);
                WriteUInt32BE(output, dirOffset + 12, (uint)data.Length);

                Buffer.BlockCopy(data, 0, output, offsets[i], data.Length);

                if (tables[i].Tag == "head")
                    headTableIndex = i;
            }

            if (headTableIndex >= 0)
            {
                uint wholeFileChecksum = ComputeTableChecksum(output, 0, output.Length);
                uint adjustment = unchecked(0xB1B0AFBAu - wholeFileChecksum);

                int headOffset = offsets[headTableIndex];
                WriteUInt32BE(output, headOffset + 8, adjustment);
                // The table directory checksum for head is defined to be
                // computed with checkSumAdjustment zeroed, so leave it alone.
            }

            return output;
        }

        private static byte[] BuildColrTable(ushort glyphCount)
        {
            const int headerSize = 14;
            const int baseRecordSize = 6;
            const int layerRecordSize = 4;

            int baseOffset = headerSize;
            int layerOffset = baseOffset + glyphCount * baseRecordSize;
            byte[] data = new byte[layerOffset + glyphCount * layerRecordSize];

            WriteUInt16BE(data, 0, 0); // version
            WriteUInt16BE(data, 2, glyphCount); // numBaseGlyphRecords
            WriteUInt32BE(data, 4, (uint)baseOffset);
            WriteUInt32BE(data, 8, (uint)layerOffset);
            WriteUInt16BE(data, 12, glyphCount); // numLayerRecords

            for (int i = 0; i < glyphCount; i++)
            {
                int record = baseOffset + i * baseRecordSize;
                WriteUInt16BE(data, record, (ushort)i); // glyphID
                WriteUInt16BE(data, record + 2, (ushort)i); // firstLayerIndex
                WriteUInt16BE(data, record + 4, 1); // numLayers

                int layer = layerOffset + i * layerRecordSize;
                WriteUInt16BE(data, layer, (ushort)i); // layer glyphID
                WriteUInt16BE(data, layer + 2, 0); // paletteIndex
            }

            return data;
        }

        private static byte[] BuildCpalTable(Color color)
        {
            byte[] data = new byte[18];

            WriteUInt16BE(data, 0, 0); // version
            WriteUInt16BE(data, 2, 1); // numPaletteEntries
            WriteUInt16BE(data, 4, 1); // numPalettes
            WriteUInt16BE(data, 6, 1); // numColorRecords
            WriteUInt32BE(data, 8, 14); // offsetFirstColorRecord
            WriteUInt16BE(data, 12, 0); // colorRecordIndices[0]

            data[14] = color.B;
            data[15] = color.G;
            data[16] = color.R;
            data[17] = 255;

            return data;
        }

        private static int Align4(int value) => (value + 3) & ~3;

        private static ushort ReadUInt16BE(byte[] data, int offset) =>
            (ushort)((data[offset] << 8) | data[offset + 1]);

        private static uint ReadUInt32BE(byte[] data, int offset) =>
            ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

        private static void WriteUInt16BE(byte[] data, int offset, ushort value)
        {
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)value;
        }

        private static void WriteUInt32BE(byte[] data, int offset, uint value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        private static uint ComputeTableChecksum(byte[] data, int offset, int length)
        {
            uint sum = 0;

            for (int i = 0; i < length; i += 4)
            {
                uint word = 0;

                for (int j = 0; j < 4; j++)
                {
                    word <<= 8;
                    int index = i + j;

                    if (index < length)
                        word |= data[offset + index];
                }

                sum = unchecked(sum + word);
            }

            return sum;
        }

        #endregion
    }
}
