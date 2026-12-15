using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for RobloxPage.xaml
    /// </summary>
    public partial class RobloxPage
    {
        public RobloxPage()
        {
            DataContext = new RobloxViewModel();
            InitializeComponent();
        }
    }
}
