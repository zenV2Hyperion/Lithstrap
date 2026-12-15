using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace Bloxstrap
{
    /// <summary>
    /// Picks up a newer release and hands the session over to it.
    ///
    /// Two rules keep this from wedging an install. The download lives in a
    /// folder named after the tag, so a binary cached for an older release can
    /// never be installed as the newest one. And the version the app reports is
    /// only recorded once the binary is actually in place, so a failed upgrade
    /// cannot claim a version it never installed and block every retry.
    /// </summary>
    static class Updater
    {
        private const string LOG_IDENT = "Updater";

        /// <summary>
        /// Every user-facing launch checks. Background children -- the watcher,
        /// the Roblox background updater, and the upgrade process itself -- are
        /// already handled by their parent and must not start more of themselves.
        /// </summary>
        public static bool ChecksEnabled =>
            App.Settings.Prop.CheckForUpdates
            && !App.LaunchSettings.BypassUpdateCheck
            && !App.LaunchSettings.UpgradeFlag.Active
            && !App.LaunchSettings.BackgroundUpdaterFlag.Active;

        /// <summary>
        /// Returns true when a newer build has been started and this process
        /// should step aside.
        /// </summary>
        public static bool CheckAndApply()
        {
            if (!ChecksEnabled)
                return false;

            // Blocking the caller is deliberate: this runs before any window is
            // created, and the whole point is that only one version is ever open.
            return Task.Run(CheckAndApplyAsync).GetAwaiter().GetResult();
        }

        private static async Task<bool> CheckAndApplyAsync()
        {
            // The watcher and the bootstrapper are both Lithstrap.exe. Two of
            // them racing over the update lock is worse than a late check.
            if (Process.GetProcessesByName(App.ProjectName).Length > 1)
            {
                App.Logger.WriteLine(LOG_IDENT, "Another instance is running, skipping the update check");
                return false;
            }

            App.Logger.WriteLine(LOG_IDENT, $"Checking for updates (running {App.Version})");

            GithubRelease? releaseInfo = await App.GetLatestRelease();

            if (releaseInfo is null)
                return false;

            if (Utilities.CompareVersions(App.Version, releaseInfo.TagName) != VersionComparison.LessThan)
            {
                App.Logger.WriteLine(LOG_IDENT, $"No updates found, latest is {releaseInfo.TagName}");
                return false;
            }

            string? downloadLocation = await DownloadRelease(releaseInfo);

            if (downloadLocation is null)
                return false;

            App.Logger.WriteLine(LOG_IDENT, $"{releaseInfo.TagName} is ready, starting the upgrade");

            ProcessStartInfo startInfo = new()
            {
                FileName = downloadLocation
            };

            startInfo.ArgumentList.Add("-upgrade");

            // Whatever this process was asked to do, the new build does instead.
            foreach (string arg in App.LaunchSettings.Args)
                startInfo.ArgumentList.Add(arg);

            // Held only while the new process starts. It waits on the same lock
            // before copying itself over the installed file.
            using var updateLock = new InterProcessLock("AutoUpdater");

            if (!updateLock.IsAcquired)
            {
                App.Logger.WriteLine(LOG_IDENT, "Another updater is already running");
                return false;
            }

            try
            {
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to start the downloaded build");
                App.Logger.WriteException(LOG_IDENT, ex);
                return false;
            }

            return true;
        }

        private static async Task<string?> DownloadRelease(GithubRelease releaseInfo)
        {
            // Releases carry the bootstrapper itself; anything else in the asset
            // list (source zips, checksums) is not runnable. A release that
            // uploads the binary under a different name is still usable -- the
            // version check below is what decides, not the file name.
            GithubReleaseAsset? asset = releaseInfo.Assets?.FirstOrDefault(
                x => x.Name.Equals($"{App.ProjectName}.exe", StringComparison.OrdinalIgnoreCase))
                ?? releaseInfo.Assets?.FirstOrDefault(
                    x => x.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

            if (asset is null)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Release {releaseInfo.TagName} has no downloadable asset");
                return null;
            }

            string directory = Path.Combine(Paths.TempUpdates, releaseInfo.TagName);
            string location = Path.Combine(directory, asset.Name);

            if (File.Exists(location) && IsRelease(location, releaseInfo.TagName))
            {
                App.Logger.WriteLine(LOG_IDENT, $"Using the cached download for {releaseInfo.TagName}");
                return location;
            }

            try
            {
                Directory.CreateDirectory(directory);
                await DownloadAsset(asset.BrowserDownloadUrl, location);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to download {releaseInfo.TagName}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }

            // A CDN redirect or a mis-tagged asset can hand back the wrong
            // build. The file's own version is the one that counts.
            if (!IsRelease(location, releaseInfo.TagName))
            {
                App.Logger.WriteLine(LOG_IDENT, $"Downloaded build does not report {releaseInfo.TagName}, discarding it");
                TryDelete(location);
                return null;
            }

            PruneOlderDownloads(releaseInfo.TagName);

            return location;
        }

        private static bool IsRelease(string path, string tag)
        {
            try
            {
                string? version = FileVersionInfo.GetVersionInfo(path).ProductVersion;
                return !String.IsNullOrWhiteSpace(version)
                    && Utilities.CompareVersions(version, tag) == VersionComparison.Equal;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void PruneOlderDownloads(string currentTag)
        {
            try
            {
                if (!Directory.Exists(Paths.TempUpdates))
                    return;

                foreach (string directory in Directory.GetDirectories(Paths.TempUpdates))
                {
                    if (String.Equals(Path.GetFileName(directory), currentTag, StringComparison.OrdinalIgnoreCase))
                        continue;

                    Directory.Delete(directory, true);
                }
            }
            catch (Exception ex)
            {
                // Housekeeping only. A locked folder is not worth failing over.
                App.Logger.WriteLine(LOG_IDENT, "Failed to prune old downloads");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // Left behind and pruned on the next release.
            }
        }

        /// <summary>
        /// Streams a release asset to disk. The body lands in a .part file and is
        /// only moved into place once it is complete, so an interrupted or
        /// truncated download can never be mistaken for an installed update.
        /// </summary>
        private static async Task DownloadAsset(string url, string destination)
        {
            string partial = destination + ".part";

            if (File.Exists(partial))
                File.Delete(partial);

            using var response = await App.HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

            response.EnsureSuccessStatusCode();

            long? expected = response.Content.Headers.ContentLength;

            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var target = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                await source.CopyToAsync(target);
            }

            long written = new FileInfo(partial).Length;

            if (expected is not null && written != expected)
            {
                File.Delete(partial);
                throw new IOException($"Downloaded {written} bytes, expected {expected}");
            }

            if (written == 0)
            {
                File.Delete(partial);
                throw new IOException("Downloaded asset is empty");
            }

            App.Logger.WriteLine(LOG_IDENT, $"Downloaded {written:N0} bytes to {Path.GetFileName(destination)}");

            File.Move(partial, destination, true);
        }
    }
}
