using CommunityToolkit.Mvvm.Input;
using System.Windows;
using System.Windows.Input;

namespace Bloxstrap.UI.ViewModels.About
{
    public class AboutViewModel : NotifyPropertyChangedViewModel
    {
        private string _updateStatus = "";
        private bool _isCheckingForUpdates;

        public string Version => string.Format(Strings.Menu_About_Version, App.Version);

        public BuildMetadataAttribute BuildMetadata => App.BuildMetadata;

        public string BuildTimestamp => BuildMetadata.Timestamp.ToFriendlyString();
        public string BuildCommitHashUrl => $"https://github.com/{App.ProjectRepository}/commit/{BuildMetadata.CommitHash}";

        public Visibility BuildInformationVisibility => App.IsProductionBuild ? Visibility.Collapsed : Visibility.Visible;
        public Visibility BuildCommitVisibility => App.IsActionBuild ? Visibility.Visible : Visibility.Collapsed;

        public ICommand CheckForUpdatesCommand => new RelayCommand(CheckForUpdates);

        public string UpdateStatus
        {
            get => _updateStatus;
            private set
            {
                _updateStatus = value;
                OnPropertyChanged(nameof(UpdateStatus));
                OnPropertyChanged(nameof(UpdateStatusVisibility));
            }
        }

        public Visibility UpdateStatusVisibility =>
            String.IsNullOrEmpty(_updateStatus) ? Visibility.Collapsed : Visibility.Visible;

        private async void CheckForUpdates()
        {
            if (_isCheckingForUpdates)
                return;

            _isCheckingForUpdates = true;
            UpdateStatus = Strings.Menu_About_UpdateChecking;

            try
            {
                GithubRelease? releaseInfo = await App.GetLatestRelease();

                if (releaseInfo is null)
                {
                    UpdateStatus = Strings.Menu_About_UpdateFailed;
                    return;
                }

                VersionComparison comparison = Utilities.CompareVersions(App.Version, releaseInfo.TagName);

                if (comparison != VersionComparison.LessThan)
                {
                    UpdateStatus = Strings.Menu_About_UpdateChecked;
                    return;
                }

                UpdateStatus = String.Format(Strings.Menu_About_UpdateAvailable, releaseInfo.TagName);

                // Not just a notification: the button installs it. Updater starts
                // the newer build with -upgrade, and this window steps aside.
                if (Updater.CheckAndApply())
                    App.Terminate();
                else
                    UpdateStatus = Strings.Menu_About_UpdateFailed;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("AboutViewModel::CheckForUpdates", "Failed to check for updates");
                App.Logger.WriteException("AboutViewModel::CheckForUpdates", ex);

                UpdateStatus = Strings.Menu_About_UpdateFailed;
            }
            finally
            {
                _isCheckingForUpdates = false;
            }
        }
    }
}
