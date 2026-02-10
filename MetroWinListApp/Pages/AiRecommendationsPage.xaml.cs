using MetroWinList.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using System.ComponentModel;

namespace MetroWinList.Pages
{
    public sealed partial class AiRecommendationsPage : Page, INotifyPropertyChanged
    {
        public AiRecommendationsViewModel ViewModel { get; set; } = null!;

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _hasError;
        public bool HasError
        {
            get => _hasError;
            set
            {
                if (_hasError != value)
                {
                    _hasError = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasError)));
                }
            }
        }

        private bool _showLibraryEmpty = true;
        public bool ShowLibraryEmpty
        {
            get => _showLibraryEmpty;
            set
            {
                if (_showLibraryEmpty != value)
                {
                    _showLibraryEmpty = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLibraryEmpty)));
                }
            }
        }

        private bool _showSimilarEmpty = true;
        public bool ShowSimilarEmpty
        {
            get => _showSimilarEmpty;
            set
            {
                if (_showSimilarEmpty != value)
                {
                    _showSimilarEmpty = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowSimilarEmpty)));
                }
            }
        }

        public AiRecommendationsPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is AiRecommendationsViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;

                ViewModel.InitializeCommand.Execute(null);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            if (ViewModel != null)
            {
                ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (e.PropertyName == nameof(ViewModel.ErrorMessage))
                {
                    HasError = !string.IsNullOrEmpty(ViewModel.ErrorMessage);
                }
                else if (e.PropertyName == nameof(ViewModel.LibraryRecommendations) ||
                         e.PropertyName == nameof(ViewModel.IsLoadingLibrary))
                {
                    ShowLibraryEmpty = ViewModel.LibraryRecommendations.Count == 0 && !ViewModel.IsLoadingLibrary;
                }
                else if (e.PropertyName == nameof(ViewModel.SimilarRecommendations) ||
                         e.PropertyName == nameof(ViewModel.IsLoadingSimilar))
                {
                    ShowSimilarEmpty = ViewModel.SimilarRecommendations.Count == 0 && !ViewModel.IsLoadingSimilar;
                }
            });
        }

        private void LibraryItem_Click(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is AiRecommendationItemViewModel item)
            {
                ViewModel?.SearchAndPlayCommand.Execute(item);
            }
        }

        private void SimilarItem_Click(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is AiRecommendationItemViewModel item)
            {
                ViewModel?.SearchAndPlayCommand.Execute(item);
            }
        }

        private void PlayRecommendation_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is AiRecommendationItemViewModel item)
            {
                ViewModel?.SearchAndPlayCommand.Execute(item);
            }
        }

        private void SimilarUrlTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                ViewModel?.GetSimilarSongsCommand.Execute(null);
            }
        }
    }
}
