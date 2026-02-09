using MetroWinList.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.ComponentModel;

namespace MetroWinList.Pages
{
    public sealed partial class PlayHistoryPage : Page, INotifyPropertyChanged
    {
        public PlayHistoryViewModel ViewModel { get; set; }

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

        private bool _showEmptyState;
        public bool ShowEmptyState
        {
            get => _showEmptyState;
            set
            {
                if (_showEmptyState != value)
                {
                    _showEmptyState = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowEmptyState)));
                }
            }
        }

        private bool _hasHistory;
        public bool HasHistory
        {
            get => _hasHistory;
            set
            {
                if (_hasHistory != value)
                {
                    _hasHistory = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasHistory)));
                }
            }
        }

        public PlayHistoryPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is PlayHistoryViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;

                ViewModel.LoadHistoryCommand.Execute(null);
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
                else if (e.PropertyName == nameof(ViewModel.TotalSongs))
                {
                    ShowEmptyState = ViewModel.TotalSongs == 0 && !ViewModel.IsLoading;
                    HasHistory = ViewModel.TotalSongs > 0;
                }
                else if (e.PropertyName == nameof(ViewModel.IsLoading))
                {
                    ShowEmptyState = ViewModel.TotalSongs == 0 && !ViewModel.IsLoading;
                }
            });
        }

        private void HistoryListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is PlayHistoryItemViewModel historyItem)
            {
                ViewModel?.PlaySongCommand.Execute(historyItem);
            }
        }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count > 0 && e.AddedItems[0] is string sortBy)
            {
                ViewModel?.ChangeSortOrderCommand.Execute(sortBy);
            }
        }
    }
}
