using MetroWinList.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace MetroWinList.Pages
{
    public sealed partial class SettingsPage : Page
    {
        public SettingsViewModel ViewModel { get; set; }

        public SettingsPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is SettingsViewModel viewModel)
            {
                ViewModel = viewModel;
                DataContext = ViewModel;

                ViewModel.LoadSettingsCommand.Execute(null);
            }
        }
    }
}
