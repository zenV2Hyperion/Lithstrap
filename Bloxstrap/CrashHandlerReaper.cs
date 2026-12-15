using System.Diagnostics;
using System.Threading;

namespace Bloxstrap
{
    /// <summary>
    /// Keeps RobloxCrashHandler.exe closed for the whole session.
    ///
    /// The client spawns a handler of its own a second or two after the player
    /// starts, and it then sits there holding the dump directory and a working
    /// set until the machine reboots. Killing it before launch only clears the
    /// leftovers from the previous session, so it is reaped on a timer too.
    ///
    /// The watcher process owns the reaper: it already lives exactly as long as
    /// the game does.
    /// </summary>
    static class CrashHandlerReaper
    {
        private const string LOG_IDENT = "CrashHandlerReaper";
        private const string ProcessName = "RobloxCrashHandler";
        private const int IntervalMs = 1000;

        private static readonly HashSet<int> _reported = new();

        private static CancellationTokenSource? _cts;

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
