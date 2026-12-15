using Bloxstrap.Models.SettingTasks.Base;

namespace Bloxstrap.Models.SettingTasks
{
    /// <summary>
    /// Copies a file the user picked into the mod overlay. The destination is a
    /// fixed client path, sometimes under more than one name, so the task holds
    /// no state of its own: the source path is the state, and an empty source
    /// means the mod is off and every destination is removed.
    /// </summary>
    public class CustomFileModTask : StringBaseTask
    {
        private readonly string[] _targets;

        /// <param name="name">Key in the pending task table, e.g. "DeathSound".</param>
        /// <param name="targets">Client-relative paths, one copy written per entry.</param>
        public CustomFileModTask(string name, params string[] targets) : base("ModPreset", name)
        {
            if (targets.Length == 0)
                throw new ArgumentException("A file mod needs at least one target path", nameof(targets));

            _targets = targets;
        }

        public IReadOnlyList<string> Targets => _targets;

        public override void Execute()
        {
            const string LOG_IDENT = "CustomFileModTask::Execute";

            bool install = !String.IsNullOrWhiteSpace(NewState) && File.Exists(NewState);

            if (!String.IsNullOrWhiteSpace(NewState) && !install)
                App.Logger.WriteLine(LOG_IDENT, $"{Name}: source '{NewState}' is gone, removing the mod instead");

            foreach (string target in _targets)
            {
                string fullPath = Path.Combine(Paths.Modifications, target);

                try
                {
                    if (!install)
                    {
                        if (File.Exists(fullPath))
                        {
                            Filesystem.AssertReadOnly(fullPath);
                            File.Delete(fullPath);
                        }

                        continue;
                    }

                    string? directory = Path.GetDirectoryName(fullPath);

                    if (!String.IsNullOrEmpty(directory))
                        Directory.CreateDirectory(directory);

                    Filesystem.AssertReadOnly(fullPath);
                    File.Copy(NewState, fullPath, true);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"{Name}: failed to write {fullPath}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            OriginalState = NewState;
        }
    }
}
