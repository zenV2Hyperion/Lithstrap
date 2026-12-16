using System.Diagnostics;
using System.Threading;

namespace Bloxstrap
{
    /// <summary>
    /// Keeps RobloxCrashHandler.exe closed for the whole session.
    ///
    /// The client spawns a handler of its own the moment the player starts, and
    /// it then sits there holding the dump directory and a working set until
    /// the machine reboots. Renaming the executable out of the version folder
    /// stops the client from launching it at all; the reaper is the fallback
    /// for copies that still get through (for example when the folder is
    /// read-only) and clears leftovers before launch.
    ///
    /// The watcher process owns the session-long reaper: it already lives
    /// exactly as long as the game does.
    /// </summary>
    static class CrashHandlerReaper
    {
        private const string LOG_IDENT = "CrashHandlerReaper";
        private const string ProcessName = "RobloxCrashHandler";
        private const int IntervalMs = 250;

        private static readonly HashSet<int> _reported = new();

        private static CancellationTokenSource? _cts;

        /// <summary>
        /// Swaps RobloxCrashHandler.exe for a stub that exits immediately, or
        /// puts the original back when the setting is turned off.
        ///
        /// Deleting the executable makes the client abort at startup with
        /// "Failed to initialize crash reporter", so the original is kept in
        /// RobloxCrashHandler.exe.orig and only the launch path changes. Called
        /// after deployment and file mods on every player launch because a
        /// Roblox update restores the package file.
        /// </summary>
        public static void ApplyBinaryPolicy(string versionDirectory)
        {
            const string LOG_IDENT = "CrashHandlerReaper";

            if (String.IsNullOrEmpty(versionDirectory))
                return;

            string binary = Path.Combine(versionDirectory, "RobloxCrashHandler.exe");
            string original = binary + ".orig";

            byte[] stub = ReadStub();

            if (!App.Settings.Prop.CloseCrashHandler)
            {
                if (!File.Exists(original))
                    return;

                try
                {
                    Filesystem.AssertReadOnly(original);

                    if (File.Exists(binary))
                    {
                        Filesystem.AssertReadOnly(binary);
                        File.Delete(binary);
                    }

                    File.Move(original, binary);
                    App.Logger.WriteLine(LOG_IDENT, "Restored RobloxCrashHandler.exe");
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Failed to restore RobloxCrashHandler.exe");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }

                return;
            }

            if (stub.Length == 0 || !File.Exists(binary))
                return;

            try
            {
                if (IsSame(binary, stub))
                    return;

                SweepOnce();

                Filesystem.AssertReadOnly(binary);
                Filesystem.AssertReadOnly(original);

                // Keep the real handler so the setting can be turned back off.
                File.Move(binary, original, true);
                Filesystem.AssertReadOnly(original);

                File.WriteAllBytes(binary, stub);
                App.Logger.WriteLine(LOG_IDENT, "Disabled RobloxCrashHandler.exe");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to disable RobloxCrashHandler.exe");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static byte[] ReadStub()
        {
            try
            {
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                string? name = Array.Find(assembly.GetManifestResourceNames(),
                    n => n.EndsWith("RobloxCrashHandlerStub.exe", StringComparison.OrdinalIgnoreCase));

                if (name is null)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Crash handler stub resource missing");
                    return Array.Empty<byte>();
                }

                using Stream? stream = assembly.GetManifestResourceStream(name);
                if (stream is null)
                    return Array.Empty<byte>();

                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                return memory.ToArray();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to load crash handler stub");
                App.Logger.WriteException(LOG_IDENT, ex);
                return Array.Empty<byte>();
            }
        }

        private static bool IsSame(string path, byte[] data)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length != data.Length)
                    return false;

                return File.ReadAllBytes(path).AsSpan().SequenceEqual(data);
            }
            catch
            {
                return false;
            }
        }

        public static void Start()
        {
            if (!App.Settings.Prop.CloseCrashHandler || _cts is not null)
                return;

            _cts = new CancellationTokenSource();

            CancellationToken token = _cts.Token;

            App.Logger.WriteLine(LOG_IDENT, "Started");

            Task.Run(() => LoopAsync(token));
        }

        public static void Stop()
        {
            if (_cts is null)
                return;

            _cts.Cancel();
            _cts.Dispose();
            _cts = null;

            App.Logger.WriteLine(LOG_IDENT, "Stopped");
        }

        /// <summary>
        /// One pass over the process table. Used by the launch path as well, so
        /// a handler left over from the last session is gone before the client
        /// has a chance to reuse it.
        /// </summary>
        public static void SweepOnce()
        {
            if (!App.Settings.Prop.CloseCrashHandler)
                return;

            Process[] handlers;

            try
            {
                handlers = Process.GetProcessesByName(ProcessName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to enumerate processes");
                App.Logger.WriteException(LOG_IDENT, ex);
                return;
            }

            foreach (Process handler in handlers)
            {
                try
                {
                    int pid = handler.Id;

                    if (_reported.Add(pid))
                        App.Logger.WriteLine(LOG_IDENT, $"Closing crash handler (pid {pid})");

                    handler.Kill();
                }
                catch (Exception ex)
                {
                    // Already exiting, or protected. The next tick retries.
                    App.Logger.WriteLine(LOG_IDENT, "Failed to close a crash handler");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
                finally
                {
                    handler.Dispose();
                }
            }
        }

        private static async Task LoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (!App.Settings.Prop.CloseCrashHandler)
                    break;

                SweepOnce();

                try
                {
                    await Task.Delay(IntervalMs, token);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }

            App.Logger.WriteLine(LOG_IDENT, "Reaper loop finished");
        }
    }
}
