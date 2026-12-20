using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Common;
using Wpf.Ui.Controls;

using Bloxstrap.UI.ViewModels.Settings;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.Elements.Controls;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        // we should cache this
        private List<SearchBarItem>? _searchIndex;

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) => SettingsSavedSnackbar.Show();
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;

            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

            VersionText.Text = $"v{App.Version}";
            RefreshCustomBackground();
            UpdatePageHeader(typeof(RobloxPage));
            RootFrame.Navigated += (_, e) => UpdatePageHeader(e.Content?.GetType());

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            gbs.Opacity = viewModel.GBSEnabled ? 1 : 0.5;
            gbs.IsEnabled = viewModel.GBSEnabled; // binding doesnt work as expected so we are setting it in here instead

            LoadState();

            string? lastPageName = App.State.Prop.LastPage;
            Type? lastPage = lastPageName is null ? null : Type.GetType(lastPageName);

            App.RemoteData.Subscribe((object? sender, EventArgs e) => {
                RemoteDataBase Data = App.RemoteData.Prop;

                AlertBar.Visibility = Data.AlertEnabled ? Visibility.Visible : Visibility.Collapsed;
                AlertBar.Message = Data.AlertContent;
                AlertBar.Severity = Data.AlertSeverity;

                if (Data.KillFlags)
                    fastflags.PageType = typeof(FastFlagsDisabled);
            });

            if (lastPage != null)
                SafeNavigate(lastPage);

            RootNavigation.Navigated += OnNavigation!;

            void OnNavigation(object? sender, RoutedNavigationEventArgs e)
            {
                INavigationItem? currentPage = RootNavigation.Current;

                App.State.Prop.LastPage = currentPage?.PageType.FullName!;

                // The editor is a child of FastFlags, so keep FastFlags lit in
                // the sidebar while the editor page is open.
                if (currentPage?.PageType == typeof(FastFlagEditorPage))
                    fastflags.IsActive = true;
            }

            // run scraper
            this.Loaded += (s, e) =>
            {
                Dispatcher.InvokeAsync(() =>
                {
                    BuildSearchIndexAutomatically();
                }, System.Windows.Threading.DispatcherPriority.Background);
            };
        }

        private void UpdatePageHeader(Type? pageType)
        {
            if (pageType is null)
                return;

            (string title, string description, SymbolRegular icon) = pageType switch
            {
                Type t when t == typeof(RobloxPage) => (Strings.Menu_Roblox_Title, Strings.Menu_Roblox_Description, SymbolRegular.Play24),
                Type t when t == typeof(IntegrationsPage) => (Strings.Menu_Integrations_Title, Strings.Menu_Integrations_Description, SymbolRegular.Add16),
                Type t when t == typeof(BehaviourPage) => (Strings.Common_Deployment, Strings.Menu_Behaviour_Description, SymbolRegular.PlaySettings20),
                Type t when t == typeof(ChannelPage) => (Strings.Menu_Sidebar_Browser, Strings.Menu_Channel_Description, SymbolRegular.Server20),
                Type t when t == typeof(ModsPage) => (Strings.Menu_Mods_Title, Strings.Menu_Mods_Description, SymbolRegular.WrenchScrewdriver20),
                Type t when t == typeof(FastFlagsPage) => (Strings.Menu_Sidebar_FastFlagSettings, Strings.Menu_FastFlags_Description, SymbolRegular.Settings28),
                Type t when t == typeof(FastFlagsDisabled) => (Strings.Menu_Sidebar_FastFlagSettings, Strings.Menu_FastFlagsDisabled_Description, SymbolRegular.Settings28),
                Type t when t == typeof(GlobalSettingsPage) => (Strings.Menu_Sidebar_Global, Strings.Menu_GBSEditor_Description, SymbolRegular.GlobeLocation20),
                Type t when t == typeof(EmotesPage) => (Strings.Menu_Emotes_Title, Strings.Menu_Emotes_Description, SymbolRegular.Emoji24),
                Type t when t == typeof(AppearancePage) => (Strings.Menu_Appearance_Title, Strings.Menu_Appearance_Description, SymbolRegular.PaintBucket24),
                Type t when t == typeof(ShortcutsPage) => (Strings.Common_Shortcuts, Strings.Menu_Shortcuts_Description, SymbolRegular.Keyboard20),
                Type t when t == typeof(FastFlagEditorPage) => (Strings.Menu_FastFlagEditor_Title, Strings.Menu_FastFlagEditor_Description, SymbolRegular.Flag24),
                Type t when t == typeof(FastFlagEditorWarningPage) => (Strings.Menu_FastFlagEditor_Title, Strings.Menu_FastFlagEditor_Description, SymbolRegular.Flag24),
                _ => (App.ProjectName, String.Empty, SymbolRegular.Settings24)
            };

            PageTitle.Text = title;
            PageDescription.Text = description;
            PageDescription.Visibility = String.IsNullOrWhiteSpace(description) ? Visibility.Collapsed : Visibility.Visible;
            PageIcon.Symbol = icon;
        }

        public void LoadState()
        {
            if (_state.Left > SystemParameters.VirtualScreenWidth)
                _state.Left = 0;

            if (_state.Top > SystemParameters.VirtualScreenHeight)
                _state.Top = 0;

            if (_state.Width > 0)
                this.Width = _state.Width;

            if (_state.Height > 0)
                this.Height = _state.Height;

            if (_state.Left > 0 && _state.Top > 0)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        #region Custom Background
        // Loads the picture chosen on the Appearance page. OnLoad copies the
        // pixels so the file is not locked, and DecodePixelWidth bounds memory
        // when someone picks a full-resolution photo or a huge GIF.
        public void RefreshCustomBackground()
        {
            string path = App.Settings.Prop.CustomBackgroundImage;

            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                CustomBackgroundImage.Source = null;
                CustomBackgroundImage.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 1920;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                CustomBackgroundImage.Source = bitmap;
                CustomBackgroundImage.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("MainWindow::RefreshCustomBackground", ex.Message);
                CustomBackgroundImage.Source = null;
                CustomBackgroundImage.Visibility = Visibility.Collapsed;
            }
        }
        #endregion

        private async void SafeNavigate(Type page)
        {
            await Task.Delay(500); // same as below

            if (page == typeof(GlobalSettingsPage) && !App.GlobalSettings.Loaded)
                return; // prevent from navigating onto disabled page

            Navigate(page);
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500); // wait for everything to finish loading
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            if (App.FastFlags.Changed || App.PendingSettingTasks.Any())
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    e.Cancel = true;
            }

            _state.Width = this.Width;
            _state.Height = this.Height;

            _state.Top = this.Top;
            _state.Left = this.Left;

            App.State.Save();
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active)
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }

        private void BuildSearchIndexAutomatically()
        {
            const string LOG_IDENT = "MainWindow::BuildSearchIndexAutomatically";

            var index = new List<SearchBarItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var navigationItems = RootNavigation.Items.OfType<NavigationItem>()
                .Concat((RootNavigation.Footer ?? new System.Collections.ObjectModel.ObservableCollection<INavigationControl>()).OfType<NavigationItem>());

            foreach (var item in navigationItems)
            {
                Type? pageType = item.PageType;

                // Collapsed items (the fast flag editor) are not reachable, so
                // sending someone to one would navigate them into a dead page.
                if (pageType is null || item.Visibility != Visibility.Visible)
                    continue;

                string pageName = item.Content as string ?? pageType.Name;

                if (seen.Add($"page|{pageName}"))
                {
                    index.Add(new SearchBarItem
                    {
                        DisplayName = pageName,
                        PageName = pageName,
                        PageType = pageType
                    });
                }

                Page? page;

                try
                {
                    page = Activator.CreateInstance(pageType) as Page;
                }
                catch (Exception ex)
                {
                    // One page that cannot be constructed used to take the whole
                    // index down with it, which left search returning nothing.
                    App.Logger.WriteLine(LOG_IDENT, $"Could not index {pageType.Name}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                    continue;
                }

                if (page is null)
                    continue;

                foreach (OptionControl control in FindLogicalChildren<OptionControl>(page))
                    Add(control.Header);

                // Sections and cards carry headings that are not OptionControls;
                // they are what people actually search for ("Theme", "Background").
                foreach (CardExpander expander in FindLogicalChildren<CardExpander>(page))
                    Add(expander.Header);

                foreach (CardControl card in FindLogicalChildren<CardControl>(page))
                    Add(card.Header);

                void Add(object? header)
                {
                    if (header is not string text || String.IsNullOrWhiteSpace(text))
                        return;

                    text = text.Trim();

                    if (!seen.Add($"{pageType.FullName}|{text}"))
                        return;

                    index.Add(new SearchBarItem
                    {
                        DisplayName = text,
                        PageName = pageName,
                        PageType = pageType
                    });
                }
            }

            _searchIndex = index;

            App.Logger.WriteLine(LOG_IDENT, $"Indexed {index.Count} entries");
        }

        /// <summary>
        /// Lower is a better match. Exact name beats a prefix, a prefix beats a
        /// page name, and a page name beats anything that merely contains the query.
        /// </summary>
        private static int Rank(SearchBarItem item, string query)
        {
            if (item.DisplayName.Equals(query, StringComparison.OrdinalIgnoreCase))
                return 0;

            if (item.DisplayName.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                return 1;

            if (item.PageName.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                return 2;

            if (item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                return 3;

            if (item.PageName.Contains(query, StringComparison.OrdinalIgnoreCase))
                return 4;

            return -1;
        }

        private List<SearchBarItem> Match(string query) =>
            (_searchIndex ?? new List<SearchBarItem>())
                .Select(item => (item, rank: Rank(item, query)))
                .Where(x => x.rank >= 0)
                .OrderBy(x => x.rank)
                .ThenBy(x => x.item.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.item)
                .Take(24)
                .ToList();

        private void NavigateToMatch(string text)
        {
            SearchBarItem? match = _searchIndex?
                .FirstOrDefault(x => x.ToString().Equals(text.Trim(), StringComparison.OrdinalIgnoreCase));

            if (match is not null)
                Navigate(match.PageType);
        }

        private static IEnumerable<T> FindLogicalChildren<T>(DependencyObject depObj) where T : DependencyObject
        {
            if (depObj == null)
                yield break;

            foreach (object rawChild in LogicalTreeHelper.GetChildren(depObj))
            {
                if (rawChild is DependencyObject child)
                {
                    if (child is T t)
                    {
                        yield return t;
                    }

                    foreach (T childOfChild in FindLogicalChildren<T>(child))
                    {
                        yield return childOfChild;
                    }
                }
            }
        }

        private void VersionChipDismiss_Click(object sender, RoutedEventArgs e)
        {
            VersionChip.Visibility = Visibility.Collapsed;
        }

        private void FloatingAddButton_Click(object sender, RoutedEventArgs e)
        {
            Navigate(typeof(FastFlagEditorPage));
        }

        private void AutoSuggestBoxTextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not AutoSuggestBox autoSuggestBox)
                return;

            var currentText = autoSuggestBox.Text?.Trim() ?? "";

            if (currentText.Length == 0)
            {
                autoSuggestBox.ItemsSource = null;
                return;
            }

            // The scrape runs on Loaded, but a page that failed to build then may
            // have left the index empty. Rebuild once rather than stay dead.
            if (_searchIndex is null || _searchIndex.Count == 0)
                BuildSearchIndexAutomatically();

            var matches = Match(currentText);

            // wpfui's AutoSuggestBox filters and compares plain strings, so what
            // it sees has to be the display text rather than the model.
            autoSuggestBox.ItemsSource = matches.Count == 0
                ? null
                : matches.Select(x => x.ToString()).ToList();

            if (matches.Count > 0 && matches[0].DisplayName.Equals(currentText, StringComparison.OrdinalIgnoreCase))
                Navigate(matches[0].PageType);
        }

        private void AutoSuggestBoxSuggestionChosen(object sender, RoutedEventArgs e)
        {
            if (sender is AutoSuggestBox autoSuggestBox && !String.IsNullOrWhiteSpace(autoSuggestBox.Text))
                NavigateToMatch(autoSuggestBox.Text);
        }

        private void AutoSuggestBoxKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Enter || sender is not AutoSuggestBox autoSuggestBox)
                return;

            var currentText = autoSuggestBox.Text?.Trim() ?? "";

            if (currentText.Length == 0)
                return;

            var matches = Match(currentText);

            if (matches.Count > 0)
            {
                Navigate(matches[0].PageType);
                e.Handled = true;
            }
        }
    }
}