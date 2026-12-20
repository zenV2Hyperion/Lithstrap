using Bloxstrap.Models.SettingTasks.Base;
using Bloxstrap.Utility;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Applies a cursor set to the mod overlay. The two classic sets come from
    /// embedded PNGs; the newer sets are drawn on demand by CursorSetGenerator so
    /// every set shares the same target list and cleanup rules.
    /// </summary>
    public class CursorSetTask : EnumBaseTask<Enums.CursorType>
    {
        private const string LOG_IDENT = "CursorSetTask";

        private const string ArrowCursorPath = @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png";
        private const string ArrowFarCursorPath = @"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png";
        private const string ArrowDecalDragPath = @"content\textures\Cursors\KeyboardMouse\ArrowCursorDecalDrag.png";

        // Every target any set can write. Switching sets clears the ones the new
        // set does not use so a leftover drag cursor cannot outlive its set.
        public static readonly string[] ManagedTargets =
        {
            ArrowCursorPath,
            ArrowFarCursorPath,
            ArrowDecalDragPath
        };

        public CursorSetTask() : base("ModPreset", "CursorType")
        {
            foreach (Enums.CursorType type in Enum.GetValues(typeof(Enums.CursorType)))
            {
                if (type == Enums.CursorType.Default)
                    continue;

                Dictionary<string, byte[]> files = BuildSet(type);

                if (files.Count > 0 && files.All(pair => FileMatches(pair.Key, pair.Value)))
                {
                    OriginalState = type;
                    break;
                }
            }
        }

        public override void Execute()
        {
            Dictionary<string, byte[]> desired = BuildSet(NewState);

            foreach (string target in ManagedTargets)
            {
                string fullPath = Path.Combine(Paths.Modifications, target);

                try
                {
                    if (desired.TryGetValue(target, out byte[]? bytes))
                    {
                        if (FileMatches(target, bytes))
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
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to apply cursor file {fullPath}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            OriginalState = NewState;
        }

        private static Dictionary<string, byte[]> BuildSet(Enums.CursorType type)
        {
            Dictionary<string, byte[]> files = new();

            if (type == Enums.CursorType.Default)
                return files;

            if (CursorSetGenerator.IsGenerated(type))
            {
                byte[] image = CursorSetGenerator.Render(type);

                files[ArrowCursorPath] = image;
                files[ArrowFarCursorPath] = image;
                files[ArrowDecalDragPath] = image;

                return files;
            }

            if (type == Enums.CursorType.From2006 || type == Enums.CursorType.From2013)
            {
                string prefix = type == Enums.CursorType.From2006 ? "Cursor.From2006" : "Cursor.From2013";

                files[ArrowCursorPath] = ReadResource($"{prefix}.ArrowCursor.png");
                files[ArrowFarCursorPath] = ReadResource($"{prefix}.ArrowFarCursor.png");
            }

            return files;
        }

        private static byte[] ReadResource(string name)
        {
            using Stream stream = Resource.GetStream(name);
            using MemoryStream memory = new();
            stream.CopyTo(memory);
            return memory.ToArray();
        }

        private static bool FileMatches(string target, byte[] bytes)
        {
            string fullPath = Path.Combine(Paths.Modifications, target);

            try
            {
                return File.Exists(fullPath)
                    && new FileInfo(fullPath).Length == bytes.Length
                    && File.ReadAllBytes(fullPath).AsSpan().SequenceEqual(bytes);
            }
            catch
            {
                return false;
            }
        }
    }
}
