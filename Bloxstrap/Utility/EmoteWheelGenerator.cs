using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Bloxstrap.AppData;

namespace Bloxstrap.Utility
{
    internal static class EmoteWheelGenerator
    {
        private const string LogIdent = "EmoteWheelGenerator";
        private const string SettingsFileName = "settings.json";
        private const string CenterImageName = "center.png";
        private const string BackgroundImageName = "background.png";
        private const int ImageLimit = 1024;
        private const string EmotesFolder = "content/textures/ui/Emotes";
        private const double GlowAngle = -45.0;

        private static readonly Color RobloxRing = Color.FromRgb(57, 59, 61);

        private static readonly string[] IconTextures =
        {
            "content/textures/ui/TopBar/emotesOn",
            "content/textures/ui/TopBar/emotesOff",
            "content/textures/ui/MenuBar/icon_emote",
            "content/textures/MenuBar/icon_emote"
        };

        private static readonly string[] ScaleSuffixes = { "", "@2x", "@3x" };

        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static readonly object SourceGate = new();
        private static readonly object SettingsGate = new();
        private static readonly object ImageGate = new();
        private static readonly object FileGate = new();
        private static readonly object PreviewGate = new();

        private static readonly Dictionary<string, LoadedImage> ImageCache = new(StringComparer.OrdinalIgnoreCase);

        private static PreviewTextures? _previewTextures;

        public static string Root => Path.Combine(Paths.Base, "EmoteWheel");

        public static string SettingsPath => Path.Combine(Root, SettingsFileName);

        private static string OriginalsRoot => Path.Combine(Root, "originals");

        private static string BackupsRoot => Path.Combine(Root, "backups");

        private static string StagingRoot => Path.Combine(Root, "staging");

        private enum Part
        {
            Skip,
            Background,
            Wheel,
            Glow,
            Marker,
            EditorWheel,
            EditorGlow,
            Icon
        }

        private sealed class LoadedImage
        {
            public byte[] Pixels { get; init; } = Array.Empty<byte>();

            public int Width { get; init; }

            public int Height { get; init; }

            public DateTime Stamp { get; init; }
        }

        private sealed class Texture
        {
            public byte[] Pixels { get; init; } = Array.Empty<byte>();

            public int Width { get; init; }

            public int Height { get; init; }
        }

        private sealed class PreviewTextures
        {
            public string Guid { get; init; } = "";

            public Texture Background { get; init; } = new();

            public Texture Wheel { get; init; } = new();

            public Texture Glow { get; init; } = new();

            public Texture Marker { get; init; } = new();

            public BitmapSource? Before { get; set; }
        }

        private sealed class Placed
        {
            public LoadedImage Image { get; init; } = new();

            public EmoteImagePlacement Placement { get; init; } = new();
        }

        private sealed class Painter
        {
            public Color Center;
            public Color? CenterEnd;
            public Color Lines;
            public Color Background;
            public double BackgroundOpacity;
            public Color Glow;
            public Color? GlowEnd;
            public Color Marker;
            public double WheelOpacity;
            public bool Editor;
            public bool Icons;
            public Color Icon;
            public Placed? CenterImage;
            public Placed? BackgroundImage;
        }

        public static bool TryParseColor(string? text, out Color color)
        {
            color = Colors.Transparent;

            if (string.IsNullOrWhiteSpace(text))
                return false;

            string value = text.Trim().TrimStart('#');

            if (value.Length == 3)
                value = string.Concat(value[0], value[0], value[1], value[1], value[2], value[2]);

            if (value.Length != 6 || !uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
                return false;

            color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }

        public static EmoteWheelSettings LoadSettings()
        {
            lock (SettingsGate)
            {
                try
                {
                    if (File.Exists(SettingsPath))
                    {
                        EmoteWheelSettings? loaded = JsonSerializer.Deserialize<EmoteWheelSettings>(File.ReadAllText(SettingsPath));

                        if (loaded != null)
                        {
                            loaded.CenterImage ??= new EmoteImagePlacement();
                            loaded.BackgroundImage ??= new EmoteImagePlacement();
                            loaded.GeneratedFiles = (loaded.GeneratedFiles ?? new List<string>())
                                .Where(value => !string.IsNullOrWhiteSpace(value))
                                .Select(NormalizeRelative)
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList();
                            return loaded;
                        }
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LogIdent, "The saved emote wheel settings could not be read: " + ex.Message);
                }
            }

            return new EmoteWheelSettings();
        }

        public static void SaveSettings(EmoteWheelSettings settings)
        {
            lock (SettingsGate)
            {
                try
                {
                    Directory.CreateDirectory(Root);
                    settings.GeneratedFiles = (settings.GeneratedFiles ?? new List<string>())
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Select(NormalizeRelative)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    string temporary = SettingsPath + ".tmp";
                    File.WriteAllText(
                        temporary,
                        JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true })
                    );
                    File.Move(temporary, SettingsPath, overwrite: true);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LogIdent, "The emote wheel settings could not be saved: " + ex.Message);
                }
            }
        }

        public static string? Validate(EmoteWheelSettings settings)
        {
            string?[] required = { settings.CenterColor, settings.LineColor, settings.BackgroundColor, settings.GlowColor, settings.MarkerColor };

            if (required.Any(value => !TryParseColor(value, out _)))
                return Strings.Menu_Emotes_Preview_InvalidColor;

            string?[] optional = { settings.CenterColorEnd, settings.GlowColorEnd };

            if (optional.Any(value => !string.IsNullOrWhiteSpace(value) && !TryParseColor(value, out _)))
                return Strings.Menu_Emotes_Preview_InvalidColor;

            if (settings.RecolorIcons && !TryParseColor(settings.IconColor, out _))
                return Strings.Menu_Emotes_Preview_InvalidColor;

            return null;
        }

        public static async Task<int> GenerateAsync(EmoteWheelSettings settings, IProgress<double>? progress, CancellationToken token)
        {
            await Gate.WaitAsync(token).ConfigureAwait(false);

            try
            {
                return await Task.Run(() => GenerateCore(settings, progress, token), token).ConfigureAwait(false);
            }
            finally
            {
                Gate.Release();
            }
        }

        public static async Task<int> RemoveAsync(EmoteWheelSettings settings, CancellationToken token)
        {
            await Gate.WaitAsync(token).ConfigureAwait(false);

            try
            {
                return await Task.Run(() => RemoveCore(settings), token).ConfigureAwait(false);
            }
            finally
            {
                Gate.Release();
            }
        }

        public static int Remove(EmoteWheelSettings settings)
        {
            Gate.Wait();

            try
            {
                return RemoveCore(settings);
            }
            finally
            {
                Gate.Release();
            }
        }

        public static (BitmapSource Before, BitmapSource After)? RenderPreview(EmoteWheelSettings settings)
        {
            try
            {
                PreviewTextures? textures = GetPreviewTextures();

                if (textures == null)
                    return null;

                Painter painter = BuildPainter(settings);
                Texture wheel = BakeWheel(textures.Wheel, textures.Background, painter);
                Texture glow = Process(Part.Glow, textures.Glow, painter);
                Texture marker = Process(Part.Marker, textures.Marker, painter);
                BitmapSource? before = textures.Before;

                if (before == null)
                {
                    before = Compose(textures.Wheel, textures.Glow, textures.Marker);
                    textures.Before = before;
                }

                return (before, Compose(wheel, glow, marker));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LogIdent, "The emote wheel preview could not be drawn: " + ex.Message);
                return null;
            }
        }

        private static PreviewTextures? GetPreviewTextures()
        {
            lock (PreviewGate)
            {
                (string Folder, string Guid)? install = ResolveInstall();

                if (install == null)
                    return null;

                (string folder, string guid) = install.Value;

                if (_previewTextures != null && string.Equals(_previewTextures.Guid, guid, StringComparison.OrdinalIgnoreCase))
                    return _previewTextures;

                Texture? Read(string name)
                {
                    string relative = EmotesFolder + "/Large/" + name + ".png";

                    try
                    {
                        if (!File.Exists(Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))))
                            return null;

                        (byte[] pixels, int width, int height) = LoadImageFile(ResolveSource(folder, guid, relative));
                        return new Texture { Pixels = pixels, Width = width, Height = height };
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(LogIdent, "Could not read preview texture " + name + ": " + ex.Message);
                        return null;
                    }
                }

                Texture? background = Read("CircleBackground");
                Texture? wheel = Read("SegmentedCircle");
                Texture? glow = Read("SelectedGradient");
                Texture? marker = Read("SelectedLine");

                if (background == null || wheel == null || glow == null || marker == null)
                    return null;

                _previewTextures = new PreviewTextures
                {
                    Guid = guid,
                    Background = background,
                    Wheel = wheel,
                    Glow = glow,
                    Marker = marker
                };

                return _previewTextures;
            }
        }

        private static int GenerateCore(EmoteWheelSettings settings, IProgress<double>? progress, CancellationToken token)
        {
            const string LOG_IDENT = "EmoteWheelGenerator::GenerateCore";

            (string Folder, string Guid)? install = ResolveInstall();

            if (install == null)
                throw new InvalidOperationException(Strings.Menu_Emotes_NoTextures);

            (string versionDirectory, string versionGuid) = install.Value;
            string emotesDirectory = Path.Combine(versionDirectory, EmotesFolder.Replace('/', Path.DirectorySeparatorChar));

            if (!Directory.Exists(emotesDirectory))
                throw new InvalidOperationException(Strings.Menu_Emotes_NoTextures);

            List<Target> targets = FindTargets(versionDirectory, settings);

            if (targets.Count == 0)
                throw new InvalidOperationException(Strings.Menu_Emotes_NoTextures);

            token.ThrowIfCancellationRequested();
            progress?.Report(0.02);

            Directory.CreateDirectory(Root);
            settings.CenterImage.Path = StoreImage(settings.CenterImage.Path, Path.Combine(Root, CenterImageName));
            settings.BackgroundImage.Path = StoreImage(settings.BackgroundImage.Path, Path.Combine(Root, BackgroundImageName));

            // Warm the original cache before any worker threads touch it.
            Dictionary<string, string> sources = new(StringComparer.OrdinalIgnoreCase);

            foreach (Target target in targets)
            {
                token.ThrowIfCancellationRequested();
                sources[target.Relative] = ResolveSource(versionDirectory, versionGuid, target.Relative);

                if (target.Part == Part.Wheel)
                {
                    string backgroundRelative = target.Relative.Replace("SegmentedCircle", "CircleBackground", StringComparison.OrdinalIgnoreCase);

                    if (File.Exists(Path.Combine(versionDirectory, backgroundRelative.Replace('/', Path.DirectorySeparatorChar))))
                        ResolveSource(versionDirectory, versionGuid, backgroundRelative);
                }
            }

            string staging = StagingRoot;

            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);

            Directory.CreateDirectory(staging);

            Painter painter = BuildPainter(settings);
            HashSet<string> previous = new(settings.GeneratedFiles ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            ConcurrentDictionary<string, byte> written = new(StringComparer.OrdinalIgnoreCase);
            int skipped = 0;
            int done = 0;

            try
            {
                Parallel.ForEach(
                    targets,
                    new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(8, targets.Count)), CancellationToken = token },
                    target =>
                    {
                        try
                        {
                            (byte[] pixels, int width, int height) = LoadImageFile(sources[target.Relative]);
                            Texture texture = new() { Pixels = pixels, Width = width, Height = height };
                            Texture result;

                            if (target.Part == Part.Wheel)
                            {
                                Texture? background = null;
                                string backgroundRelative = target.Relative.Replace("SegmentedCircle", "CircleBackground", StringComparison.OrdinalIgnoreCase);
                                string backgroundKey = NormalizeRelative(backgroundRelative);

                                if (sources.TryGetValue(backgroundKey, out string? backgroundSource) || sources.TryGetValue(backgroundRelative, out backgroundSource))
                                {
                                    (byte[] bp, int bw, int bh) = LoadImageFile(backgroundSource);
                                    background = new Texture { Pixels = bp, Width = bw, Height = bh };
                                }

                                result = BakeWheel(texture, background, painter);
                            }
                            else
                            {
                                result = Process(target.Part, texture, painter);
                            }

                            string staged = Path.Combine(staging, target.Relative.Replace('/', Path.DirectorySeparatorChar));
                            SavePng(staged, result.Pixels, result.Width, result.Height);
                            written[target.Relative] = 0;
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            Interlocked.Increment(ref skipped);
                            App.Logger.WriteLine(LOG_IDENT, "Skipped " + target.Relative + ": " + ex.Message);
                        }

                        progress?.Report(0.05 + 0.85 * Interlocked.Increment(ref done) / targets.Count);
                    }
                );

                token.ThrowIfCancellationRequested();

                if (written.Count == 0)
                    throw new InvalidOperationException(Strings.Menu_Emotes_NoneFound);

                Directory.CreateDirectory(Paths.Modifications);
                HashSet<string> targetSet = new(targets.Select(target => target.Relative), StringComparer.OrdinalIgnoreCase);

                // Back up any pre-existing user file that is not from a previous
                // emote-wheel apply, so removing the theme restores it.
                foreach (Target target in targets)
                {
                    if (previous.Contains(target.Relative))
                        continue;

                    string destination = GetModificationPath(target.Relative);
                    string backup = GetBackupPath(target.Relative);

                    if (File.Exists(destination) && !File.Exists(backup))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                        File.Copy(destination, backup, overwrite: true);
                    }
                }

                // Drop files generated by an earlier apply that are no longer
                // part of the theme (editor toggle off, icons off, etc.).
                foreach (string old in previous)
                {
                    if (!targetSet.Contains(old))
                        RestoreOrDelete(old);
                }

                foreach (Target target in targets)
                {
                    string staged = Path.Combine(staging, target.Relative.Replace('/', Path.DirectorySeparatorChar));

                    if (!File.Exists(staged))
                        continue;

                    string destination = GetModificationPath(target.Relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    CopyFileAtomic(staged, destination);
                }

                List<string> generated = new();

                foreach (Target target in targets)
                {
                    if (written.ContainsKey(target.Relative))
                        generated.Add(target.Relative);
                    else if (previous.Contains(target.Relative) && File.Exists(GetModificationPath(target.Relative)))
                        generated.Add(target.Relative);
                }

                settings.GeneratedFiles = generated;
                settings.RobloxVersion = versionGuid;
                settings.GeneratedUtc = DateTime.UtcNow;
                SaveSettings(settings);
                PruneOriginals(versionGuid);
                progress?.Report(1.0);
                App.Logger.WriteLine(
                    LOG_IDENT,
                    "Restyled " + written.Count + " emote textures for Roblox " + versionGuid + (skipped > 0 ? ", skipped " + skipped : "")
                );

                return written.Count;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(staging))
                        Directory.Delete(staging, recursive: true);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Could not clean the staging folder: " + ex.Message);
                }
            }
        }

        private static int RemoveCore(EmoteWheelSettings settings)
        {
            int changed = 0;

            foreach (string relative in settings.GeneratedFiles ?? new List<string>())
            {
                if (RestoreOrDelete(relative))
                    changed++;
            }

            settings.GeneratedFiles = new List<string>();
            settings.GeneratedUtc = default;
            SaveSettings(settings);
            App.Logger.WriteLine(LogIdent, "Removed the emote wheel theme (" + changed + " overlay files)");
            return changed;
        }

        private static bool RestoreOrDelete(string relative)
        {
            relative = NormalizeRelative(relative);
            string destination = GetModificationPath(relative);
            string backup = GetBackupPath(relative);
            bool changed = false;

            try
            {
                if (File.Exists(backup))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    CopyFileAtomic(backup, destination);
                    File.Delete(backup);
                    CleanupEmptyDirectory(Path.GetDirectoryName(backup));
                    changed = true;
                }
                else if (File.Exists(destination))
                {
                    Filesystem.AssertReadOnly(destination);
                    File.Delete(destination);
                    changed = true;
                }

                CleanupEmptyDirectories(destination);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LogIdent, "Could not restore " + relative + ": " + ex.Message);
            }

            return changed;
        }

        private static string GetModificationPath(string relative) =>
            Path.Combine(Paths.Modifications, relative.Replace('/', Path.DirectorySeparatorChar));

        private static string GetBackupPath(string relative) =>
            Path.Combine(BackupsRoot, relative.Replace('/', Path.DirectorySeparatorChar));

        private static string NormalizeRelative(string relative) =>
            relative.Replace('\\', '/').TrimStart('/');

        private static void CleanupEmptyDirectories(string filePath)
        {
            try
            {
                string? directory = Path.GetDirectoryName(filePath);
                string root = Path.GetFullPath(Paths.Modifications).TrimEnd(Path.DirectorySeparatorChar);

                while (!string.IsNullOrEmpty(directory)
                    && directory.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(directory.TrimEnd(Path.DirectorySeparatorChar), root, StringComparison.OrdinalIgnoreCase))
                {
                    if (!Directory.Exists(directory) || Directory.EnumerateFileSystemEntries(directory).Any())
                        break;

                    Directory.Delete(directory);
                    directory = Path.GetDirectoryName(directory);
                }
            }
            catch
            {
                // Leftover empty folders are harmless.
            }
        }

        private static void CleanupEmptyDirectory(string? directory)
        {
            if (!string.IsNullOrEmpty(directory))
                CleanupEmptyDirectories(Path.Combine(directory, "placeholder"));
        }

        private static (string Folder, string Guid)? ResolveInstall()
        {
            List<string> candidates = new();

            try
            {
                string guid = App.RobloxState.Prop.Player.VersionGuid;

                if (!string.IsNullOrWhiteSpace(guid))
                    candidates.Add(Path.Combine(Paths.Versions, guid));
            }
            catch
            {
                // State may not have loaded in a test context.
            }

            try
            {
                candidates.Add(new RobloxPlayerData().Directory);
            }
            catch
            {
                // Fall through to the directory scans.
            }

            AddVersionFolders(Paths.Versions, candidates);
            AddVersionFolders(Path.Combine(Paths.Roblox, "Versions"), candidates);

            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                string full;

                try
                {
                    full = Path.GetFullPath(candidate);
                }
                catch
                {
                    continue;
                }

                if (!seen.Add(full))
                    continue;

                if (Directory.Exists(Path.Combine(full, EmotesFolder.Replace('/', Path.DirectorySeparatorChar))))
                    return (full, Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar)));
            }

            return null;
        }

        private static void AddVersionFolders(string root, List<string> candidates)
        {
            try
            {
                if (Directory.Exists(root))
                    candidates.AddRange(Directory.EnumerateDirectories(root).OrderByDescending(Directory.GetLastWriteTimeUtc));
            }
            catch
            {
                // Ignore inaccessible version folders.
            }
        }

        private static string ResolveSource(string versionDirectory, string versionGuid, string relative)
        {
            lock (SourceGate)
            {
                string safeGuid = string.IsNullOrWhiteSpace(versionGuid) ? "unknown" : versionGuid;
                string cached = Path.Combine(OriginalsRoot, safeGuid, relative.Replace('/', Path.DirectorySeparatorChar));

                if (File.Exists(cached))
                    return cached;

                // A Roblox update brings a new version folder, and the bootstrapper may
                // already have copied our overlay over its textures before this runs.
                // The same texture from an earlier version's cache is still the clean original.
                if (Directory.Exists(OriginalsRoot))
                {
                    foreach (string folder in Directory.EnumerateDirectories(OriginalsRoot))
                    {
                        string candidate = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));

                        if (File.Exists(candidate))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
                            File.Copy(candidate, cached, overwrite: true);
                            return cached;
                        }
                    }
                }

                string installed = Path.Combine(versionDirectory, relative.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(installed))
                    throw new FileNotFoundException("The original texture is missing", relative);

                Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
                File.Copy(installed, cached, overwrite: true);
                return cached;
            }
        }

        private static void PruneOriginals(string versionGuid)
        {
            try
            {
                if (!Directory.Exists(OriginalsRoot))
                    return;

                foreach (string folder in Directory.EnumerateDirectories(OriginalsRoot))
                {
                    if (string.Equals(Path.GetFileName(folder), versionGuid, StringComparison.OrdinalIgnoreCase))
                        continue;

                    Directory.Delete(folder, recursive: true);
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LogIdent, "Old cached originals could not be removed: " + ex.Message);
            }
        }

        private static string? StoreImage(string? source, string destination)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                if (File.Exists(destination))
                    File.Delete(destination);

                return null;
            }

            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                return destination;

            if (!File.Exists(source))
            {
                App.Logger.WriteLine(LogIdent, "The image " + Path.GetFileName(source) + " no longer exists, leaving it out");
                return File.Exists(destination) ? destination : null;
            }

            (byte[] pixels, int width, int height) = LoadImageFile(source);
            (pixels, width, height) = Shrink(pixels, width, height, ImageLimit);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            SavePng(destination, pixels, width, height);
            return destination;
        }

        private static Painter BuildPainter(EmoteWheelSettings settings)
        {
            Painter painter = new()
            {
                Center = ParseOr(settings.CenterColor, Colors.White),
                CenterEnd = TryParseColor(settings.CenterColorEnd, out Color centerEnd) ? centerEnd : null,
                Lines = ParseOr(settings.LineColor, Colors.White),
                Background = ParseOr(settings.BackgroundColor, Colors.Black),
                BackgroundOpacity = Math.Clamp(settings.BackgroundOpacity, 0.0, 1.0),
                Glow = ParseOr(settings.GlowColor, Colors.White),
                GlowEnd = TryParseColor(settings.GlowColorEnd, out Color glowEnd) ? glowEnd : null,
                Marker = ParseOr(settings.MarkerColor, Colors.White),
                WheelOpacity = Math.Clamp(settings.WheelOpacity, 0.1, 1.0),
                Editor = settings.RecolorEditor,
                Icons = settings.RecolorIcons,
                Icon = ParseOr(settings.IconColor, Colors.White)
            };

            painter.CenterImage = LoadPlaced(settings.CenterImage, Path.Combine(Root, CenterImageName));
            painter.BackgroundImage = LoadPlaced(settings.BackgroundImage, Path.Combine(Root, BackgroundImageName));
            return painter;
        }

        private static Color ParseOr(string? text, Color fallback) =>
            TryParseColor(text, out Color color) ? color : fallback;

        private static Placed? LoadPlaced(EmoteImagePlacement placement, string stored)
        {
            string? path = placement.Path;

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                path = File.Exists(stored) ? stored : null;

            if (path == null)
                return null;

            LoadedImage? image = LoadImage(path);
            return image == null ? null : new Placed { Image = image, Placement = placement };
        }

        private static LoadedImage? LoadImage(string path)
        {
            try
            {
                DateTime stamp = File.GetLastWriteTimeUtc(path);

                lock (ImageGate)
                {
                    if (ImageCache.TryGetValue(path, out LoadedImage? cached) && cached.Stamp == stamp)
                        return cached;
                }

                (byte[] pixels, int width, int height) = LoadImageFile(path);
                (pixels, width, height) = Shrink(pixels, width, height, ImageLimit);
                LoadedImage image = new() { Pixels = pixels, Width = width, Height = height, Stamp = stamp };

                lock (ImageGate)
                {
                    if (ImageCache.Count > 8)
                        ImageCache.Clear();

                    ImageCache[path] = image;
                }

                return image;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LogIdent, "The image " + Path.GetFileName(path) + " could not be read: " + ex.Message);
                return null;
            }
        }

        private static List<Target> FindTargets(string versionDirectory, EmoteWheelSettings settings)
        {
            List<Target> targets = new();
            string emotes = Path.Combine(versionDirectory, EmotesFolder.Replace('/', Path.DirectorySeparatorChar));

            foreach (string file in Directory.EnumerateFiles(emotes, "*.png", SearchOption.AllDirectories))
            {
                string relative = NormalizeRelative(Path.GetRelativePath(versionDirectory, file));
                Part part = Classify(relative);

                if (part == Part.Skip || (!settings.RecolorEditor && (part == Part.EditorWheel || part == Part.EditorGlow)))
                    continue;

                if (!settings.RecolorIcons && part == Part.Icon)
                    continue;

                targets.Add(new Target { Relative = relative, Part = part });
            }

            if (settings.RecolorIcons)
            {
                foreach (string icon in IconTextures)
                {
                    foreach (string suffix in ScaleSuffixes)
                    {
                        string relative = icon + suffix + ".png";

                        if (File.Exists(Path.Combine(versionDirectory, relative.Replace('/', Path.DirectorySeparatorChar))))
                            targets.Add(new Target { Relative = relative, Part = Part.Icon });
                    }
                }
            }

            return targets
                .GroupBy(target => target.Relative, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(target => target.Relative, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Part Classify(string relative)
        {
            string name = Path.GetFileNameWithoutExtension(relative);
            int at = name.IndexOf('@');

            if (at > 0)
                name = name.Substring(0, at);

            bool editor = relative.Contains("/Editor/", StringComparison.OrdinalIgnoreCase);

            switch (name.ToLowerInvariant())
            {
                case "circlebackground":
                    return Part.Background;
                case "segmentedcircle":
                    return Part.Wheel;
                case "selectedgradient":
                    return Part.Glow;
                case "selectedline":
                    return Part.Marker;
                case "wheel" when editor:
                    return Part.EditorWheel;
                case "orangehighlight" when editor:
                    return Part.EditorGlow;
                case "emotesicon":
                case "emotesradialicon":
                    return Part.Icon;
                default:
                    return Part.Skip;
            }
        }

        private sealed class Target
        {
            public string Relative { get; init; } = "";

            public Part Part { get; init; }
        }

        private static Texture Process(Part part, Texture source, Painter painter)
        {
            byte[] pixels = (byte[])source.Pixels.Clone();
            int width = source.Width;
            int height = source.Height;

            switch (part)
            {
                case Part.Background:
                    PaintBackground(pixels, width, height, painter);
                    break;
                case Part.Wheel:
                    PaintWheel(pixels, width, height, painter);
                    break;
                case Part.Glow:
                    PaintFlat(pixels, width, height, painter.Glow, painter.GlowEnd, 1.0);
                    break;
                case Part.Marker:
                    PaintFlat(pixels, width, height, painter.Marker, null, 1.0);
                    break;
                case Part.EditorWheel:
                    PaintSplit(pixels, painter.Background, painter.Lines);
                    break;
                case Part.EditorGlow:
                    PaintFlat(pixels, width, height, painter.Glow, painter.GlowEnd, 1.0);
                    break;
                case Part.Icon:
                    PaintShaded(pixels, painter.Icon);
                    break;
            }

            return new Texture { Pixels = pixels, Width = width, Height = height };
        }

        private static Texture BakeWheel(Texture wheel, Texture? background, Painter painter)
        {
            Texture lines = Process(Part.Wheel, wheel, painter);
            int width = lines.Width;
            int height = lines.Height;
            byte[] ring = new byte[width * height * 4];

            if (background != null)
            {
                Parallel.For(0, height, y =>
                {
                    for (int x = 0; x < width; x++)
                    {
                        double sx = (x + 0.5) * background.Width / width - 0.5;
                        double sy = (y + 0.5) * background.Height / height - 0.5;
                        (double r, double g, double b, double a) = Bilinear(background.Pixels, background.Width, background.Height, sx, sy);
                        Write(ring, (y * width + x) * 4, r, g, b, a);
                    }
                });
            }
            else
            {
                double center = width / 2.0;
                double radius = Math.Min(width, height) / 2.0;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        double distance = Math.Sqrt((x + 0.5 - center) * (x + 0.5 - center) + (y + 0.5 - height / 2.0) * (y + 0.5 - height / 2.0));
                        Write(ring, (y * width + x) * 4, 0, 0, 0, Math.Clamp(radius - distance, 0.0, 1.0));
                    }
                }
            }

            PaintBackground(ring, width, height, painter);
            byte[] pixels = lines.Pixels;

            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (y * width + x) * 4;
                    double top = pixels[offset + 3] / 255.0;
                    double under = ring[offset + 3] / 255.0;
                    double alpha = top + under * (1 - top);

                    if (alpha <= 0)
                        continue;

                    double keep = under * (1 - top);
                    Write(
                        pixels,
                        offset,
                        (pixels[offset + 2] * top + ring[offset + 2] * keep) / alpha,
                        (pixels[offset + 1] * top + ring[offset + 1] * keep) / alpha,
                        (pixels[offset] * top + ring[offset] * keep) / alpha,
                        alpha
                    );
                }
            });

            return lines;
        }

        private static void PaintBackground(byte[] pixels, int width, int height, Painter painter)
        {
            int maxAlpha = 1;

            for (int i = 3; i < pixels.Length; i += 4)
                maxAlpha = Math.Max(maxAlpha, pixels[i]);

            Placed? image = painter.BackgroundImage;

            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (y * width + x) * 4;
                    double coverage = pixels[offset + 3] / (double)maxAlpha;

                    if (coverage <= 0)
                        continue;

                    double r = painter.Background.R;
                    double g = painter.Background.G;
                    double b = painter.Background.B;
                    double alpha = coverage * painter.BackgroundOpacity;

                    if (image != null)
                    {
                        (double ir, double ig, double ib, double ia) = Sample(image, (x + 0.5) / width, (y + 0.5) / height);
                        ia *= image.Placement.Opacity;
                        double mixed = Math.Max(alpha, coverage * ia);

                        if (mixed > 0)
                        {
                            double imageShare = coverage * ia / mixed;
                            r = r + (ir - r) * imageShare;
                            g = g + (ig - g) * imageShare;
                            b = b + (ib - b) * imageShare;
                        }

                        alpha = mixed;
                    }

                    Write(pixels, offset, r, g, b, alpha);
                }
            });
        }

        private static void PaintWheel(byte[] pixels, int width, int height, Painter painter)
        {
            (double low, double high) = LumaRange(pixels);
            double span = Math.Max(1.0, high - low);
            int top = height;
            int bottom = -1;
            int left = width;
            int right = -1;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (y * width + x) * 4;

                    if (pixels[offset + 3] > 200 && (Luma(pixels, offset) - low) / span < 0.25)
                    {
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                    }
                }
            }

            bool hasDisc = bottom >= top && right >= left;
            double discHeight = Math.Max(1, bottom - top + 1);
            double discWidth = Math.Max(1, right - left + 1);
            Placed? image = painter.CenterImage;

            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (y * width + x) * 4;
                    byte a = pixels[offset + 3];

                    if (a == 0)
                        continue;

                    double t = Math.Clamp((Luma(pixels, offset) - low) / span, 0.0, 1.0);
                    double v = hasDisc ? Math.Clamp((y - top) / discHeight, 0.0, 1.0) : 0.5;
                    Color center = painter.CenterEnd is Color end ? Lerp(painter.Center, end, v) : painter.Center;
                    double cr = center.R;
                    double cg = center.G;
                    double cb = center.B;

                    if (image != null && hasDisc)
                    {
                        (double ir, double ig, double ib, double ia) = Sample(image, (x + 0.5 - left) / discWidth, (y + 0.5 - top) / discHeight);
                        ia *= image.Placement.Opacity;
                        cr += (ir - cr) * ia;
                        cg += (ig - cg) * ia;
                        cb += (ib - cb) * ia;
                    }

                    double r = cr + (painter.Lines.R - cr) * t;
                    double g = cg + (painter.Lines.G - cg) * t;
                    double b = cb + (painter.Lines.B - cb) * t;
                    Write(pixels, offset, r, g, b, a / 255.0 * painter.WheelOpacity);
                }
            });
        }

        private static void PaintFlat(byte[] pixels, int width, int height, Color start, Color? end, double opacity)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int offset = (y * width + x) * 4;
                    byte a = pixels[offset + 3];

                    if (a == 0)
                        continue;

                    Color color = end is Color last ? Lerp(start, last, width > 1 ? x / (double)(width - 1) : 0) : start;
                    Write(pixels, offset, color.R, color.G, color.B, a / 255.0 * opacity);
                }
            }
        }

        private static void PaintSplit(byte[] pixels, Color dark, Color light)
        {
            (double low, double high) = LumaRange(pixels);
            double span = Math.Max(1.0, high - low);

            for (int offset = 0; offset < pixels.Length; offset += 4)
            {
                byte a = pixels[offset + 3];

                if (a == 0)
                    continue;

                double t = Math.Clamp((Luma(pixels, offset) - low) / span, 0.0, 1.0);
                Write(
                    pixels,
                    offset,
                    dark.R + (light.R - dark.R) * t,
                    dark.G + (light.G - dark.G) * t,
                    dark.B + (light.B - dark.B) * t,
                    a / 255.0
                );
            }
        }

        private static void PaintShaded(byte[] pixels, Color color)
        {
            (_, double high) = LumaRange(pixels);
            double top = Math.Max(1.0, high);

            for (int offset = 0; offset < pixels.Length; offset += 4)
            {
                byte a = pixels[offset + 3];

                if (a == 0)
                    continue;

                double shade = Math.Clamp(Luma(pixels, offset) / top, 0.0, 1.0);
                Write(pixels, offset, color.R * shade, color.G * shade, color.B * shade, a / 255.0);
            }
        }

        private static (double Low, double High) LumaRange(byte[] pixels)
        {
            double low = double.MaxValue;
            double high = 0;

            for (int offset = 0; offset < pixels.Length; offset += 4)
            {
                if (pixels[offset + 3] < 32)
                    continue;

                double luma = Luma(pixels, offset);
                low = Math.Min(low, luma);
                high = Math.Max(high, luma);
            }

            return low == double.MaxValue ? (0, 255) : (low, high);
        }

        private static double Luma(byte[] pixels, int offset) =>
            0.0722 * pixels[offset] + 0.7152 * pixels[offset + 1] + 0.2126 * pixels[offset + 2];

        private static Color Lerp(Color from, Color to, double t) =>
            Color.FromRgb(
                (byte)Math.Round(from.R + (to.R - from.R) * t),
                (byte)Math.Round(from.G + (to.G - from.G) * t),
                (byte)Math.Round(from.B + (to.B - from.B) * t)
            );

        private static void Write(byte[] pixels, int offset, double r, double g, double b, double alpha)
        {
            pixels[offset] = (byte)Math.Clamp(Math.Round(b), 0, 255);
            pixels[offset + 1] = (byte)Math.Clamp(Math.Round(g), 0, 255);
            pixels[offset + 2] = (byte)Math.Clamp(Math.Round(r), 0, 255);
            pixels[offset + 3] = (byte)Math.Clamp(Math.Round(alpha * 255.0), 0, 255);
        }

        private static (double R, double G, double B, double A) Sample(Placed placed, double u, double v)
        {
            EmoteImagePlacement placement = placed.Placement;
            LoadedImage image = placed.Image;
            double scale = Math.Clamp(placement.Scale, 0.1, 5.0);
            double du = u - 0.5 - placement.OffsetX;
            double dv = v - 0.5 - placement.OffsetY;
            double radians = -placement.Rotation * Math.PI / 180.0;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            double ru = (du * cos - dv * sin) / scale;
            double rv = (du * sin + dv * cos) / scale;
            double side = Math.Min(image.Width, image.Height);
            double px = image.Width / 2.0 + ru * side - 0.5;
            double py = image.Height / 2.0 + rv * side - 0.5;
            return Bilinear(image.Pixels, image.Width, image.Height, px, py);
        }

        private static (double R, double G, double B, double A) Bilinear(byte[] pixels, int width, int height, double px, double py)
        {
            if (px < -1 || py < -1 || px > width || py > height)
                return (0, 0, 0, 0);

            int x0 = (int)Math.Floor(px);
            int y0 = (int)Math.Floor(py);
            double fx = px - x0;
            double fy = py - y0;
            double r = 0;
            double g = 0;
            double b = 0;
            double a = 0;

            for (int j = 0; j < 2; j++)
            {
                for (int i = 0; i < 2; i++)
                {
                    int x = x0 + i;
                    int y = y0 + j;

                    if (x < 0 || y < 0 || x >= width || y >= height)
                        continue;

                    double weight = (i == 0 ? 1 - fx : fx) * (j == 0 ? 1 - fy : fy);
                    int offset = (y * width + x) * 4;
                    double alpha = pixels[offset + 3] / 255.0 * weight;
                    b += pixels[offset] * alpha;
                    g += pixels[offset + 1] * alpha;
                    r += pixels[offset + 2] * alpha;
                    a += alpha;
                }
            }

            return a <= 0 ? (0, 0, 0, 0) : (r / a, g / a, b / a, a);
        }

        private static BitmapSource Compose(Texture wheel, Texture glow, Texture marker)
        {
            int size = wheel.Width;
            double center = size / 2.0;
            double[] canvas = new double[size * size * 4];
            double radius = size / 2.0;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double distance = Math.Sqrt((x + 0.5 - center) * (x + 0.5 - center) + (y + 0.5 - center) * (y + 0.5 - center));
                    double a = Math.Clamp(radius - distance, 0.0, 1.0);
                    int offset = (y * size + x) * 4;
                    canvas[offset] = RobloxRing.B * a;
                    canvas[offset + 1] = RobloxRing.G * a;
                    canvas[offset + 2] = RobloxRing.R * a;
                    canvas[offset + 3] = a;
                }
            }

            Draw(canvas, size, glow, 0, glow.Height / 2.0, center, center, GlowAngle);
            Draw(canvas, size, wheel, wheel.Width / 2.0, wheel.Height / 2.0, center, center, 0);
            double radians = GlowAngle * Math.PI / 180.0;
            double reach = wheel.Width / 2.0 - marker.Width / 2.0 - 2;
            Draw(
                canvas,
                size,
                marker,
                marker.Width / 2.0,
                marker.Height / 2.0,
                center + Math.Cos(radians) * reach,
                center + Math.Sin(radians) * reach,
                GlowAngle
            );

            byte[] pixels = new byte[size * size * 4];

            for (int offset = 0; offset < pixels.Length; offset += 4)
            {
                double a = canvas[offset + 3];

                if (a <= 0)
                    continue;

                pixels[offset] = (byte)Math.Clamp(Math.Round(canvas[offset] / a), 0, 255);
                pixels[offset + 1] = (byte)Math.Clamp(Math.Round(canvas[offset + 1] / a), 0, 255);
                pixels[offset + 2] = (byte)Math.Clamp(Math.Round(canvas[offset + 2] / a), 0, 255);
                pixels[offset + 3] = (byte)Math.Clamp(Math.Round(a * 255.0), 0, 255);
            }

            return CreateBitmap(pixels, size, size);
        }

        private static void Draw(double[] canvas, int size, Texture texture, double anchorX, double anchorY, double x, double y, double angle)
        {
            double radians = angle * Math.PI / 180.0;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            double reach = Math.Sqrt(texture.Width * texture.Width + texture.Height * texture.Height);
            int minX = Math.Max(0, (int)Math.Floor(x - reach));
            int maxX = Math.Min(size - 1, (int)Math.Ceiling(x + reach));
            int minY = Math.Max(0, (int)Math.Floor(y - reach));
            int maxY = Math.Min(size - 1, (int)Math.Ceiling(y + reach));

            Parallel.For(minY, maxY + 1, py =>
            {
                for (int px = minX; px <= maxX; px++)
                {
                    double dx = px + 0.5 - x;
                    double dy = py + 0.5 - y;
                    double sx = dx * cos + dy * sin + anchorX - 0.5;
                    double sy = -dx * sin + dy * cos + anchorY - 0.5;
                    (double r, double g, double b, double a) = Bilinear(texture.Pixels, texture.Width, texture.Height, sx, sy);

                    if (a <= 0)
                        continue;

                    int offset = (py * size + px) * 4;
                    double keep = 1 - a;
                    canvas[offset] = b * a + canvas[offset] * keep;
                    canvas[offset + 1] = g * a + canvas[offset + 1] * keep;
                    canvas[offset + 2] = r * a + canvas[offset + 2] * keep;
                    canvas[offset + 3] = a + canvas[offset + 3] * keep;
                }
            });
        }

        private static (byte[] Pixels, int Width, int Height) LoadImageFile(string path)
        {
            lock (FileGate)
            {
                using FileStream stream = File.OpenRead(path);
                BitmapDecoder decoder = BitmapDecoder.Create(
                    stream,
                    BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile,
                    BitmapCacheOption.OnLoad
                );
                BitmapSource frame = decoder.Frames[0];

                if (frame.Format != PixelFormats.Bgra32)
                    frame = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);

                int width = frame.PixelWidth;
                int height = frame.PixelHeight;
                byte[] pixels = new byte[width * height * 4];
                frame.CopyPixels(pixels, width * 4, 0);
                return (pixels, width, height);
            }
        }

        private static void SavePng(string path, byte[] pixels, int width, int height)
        {
            lock (FileGate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temporary = path + ".tmp";
                PngBitmapEncoder encoder = new();
                encoder.Frames.Add(BitmapFrame.Create(CreateBitmap(pixels, width, height)));

                try
                {
                    using (FileStream stream = File.Create(temporary))
                        encoder.Save(stream);

                    File.Move(temporary, path, overwrite: true);
                }
                finally
                {
                    if (File.Exists(temporary))
                    {
                        try
                        {
                            File.Delete(temporary);
                        }
                        catch
                        {
                            // Best-effort cleanup of a failed temporary file.
                        }
                    }
                }
            }
        }

        private static void CopyFileAtomic(string source, string destination)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Filesystem.AssertReadOnly(destination);
            string temporary = destination + ".tmp";

            try
            {
                File.Copy(source, temporary, overwrite: true);
                File.Move(temporary, destination, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try
                    {
                        File.Delete(temporary);
                    }
                    catch
                    {
                        // Best-effort cleanup of a failed temporary file.
                    }
                }
            }
        }

        private static (byte[] Pixels, int Width, int Height) Shrink(byte[] pixels, int width, int height, int limit)
        {
            int longest = Math.Max(width, height);

            if (longest <= limit)
                return (pixels, width, height);

            double scale = (double)limit / longest;
            int newWidth = Math.Max(1, (int)Math.Round(width * scale));
            int newHeight = Math.Max(1, (int)Math.Round(height * scale));
            byte[] resized = new byte[newWidth * newHeight * 4];

            Parallel.For(0, newHeight, y =>
            {
                double sy = (y + 0.5) * height / newHeight - 0.5;

                for (int x = 0; x < newWidth; x++)
                {
                    double sx = (x + 0.5) * width / newWidth - 0.5;
                    (double r, double g, double b, double a) = Bilinear(pixels, width, height, sx, sy);

                    if (a <= 0)
                        continue;

                    Write(resized, (y * newWidth + x) * 4, r, g, b, a);
                }
            });

            return (resized, newWidth, newHeight);
        }

        private static BitmapSource CreateBitmap(byte[] pixels, int width, int height)
        {
            BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
