using MetroWinListDb.Models;
using MetroWinList.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.ComponentModel;

namespace MetroWinList.Pages
{
    public sealed partial class SearchPage : Page, INotifyPropertyChanged
    {
        public SearchViewModel ViewModel { get; set; }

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

        private bool _showNoResults;
        public bool ShowNoResults
        {
            get => _showNoResults;
            set
            {
                if (_showNoResults != value)
                {
                    _showNoResults = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowNoResults)));
                }
            }
        }

        private Visibility _showCardsView = Visibility.Visible;
        public Visibility ShowCardsView
        {
            get => _showCardsView;
            set
            {
                if (_showCardsView != value)
                {
                    _showCardsView = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowCardsView)));
                }
            }
        }

        private Visibility _showTableView = Visibility.Collapsed;
        public Visibility ShowTableView
        {
            get => _showTableView;
            set
            {
                if (_showTableView != value)
                {
                    _showTableView = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowTableView)));
                }
            }
        }

        private Visibility _showCarouselView = Visibility.Collapsed;
        public Visibility ShowCarouselView
        {
            get => _showCarouselView;
            set
            {
                if (_showCarouselView != value)
                {
                    _showCarouselView = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowCarouselView)));
                }
            }
        }

        public SearchPage()
        {
            this.InitializeComponent();
            UpdateViewButtonStyles();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is SearchViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;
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
                    if (!string.IsNullOrEmpty(ViewModel.ErrorMessage))
                    {
                        if (ViewModel.ErrorMessage.StartsWith("SUCCESS:"))
                        {
                            var message = ViewModel.ErrorMessage.Substring(8);
                            ShowNotification(message, InfoBarSeverity.Success);
                            HasError = false;
                        }
                        else if (ViewModel.ErrorMessage.StartsWith("ERROR:"))
                        {
                            var message = ViewModel.ErrorMessage.Substring(6);
                            ShowNotification(message, InfoBarSeverity.Error);
                            HasError = true;
                        }
                        else
                        {
                            ShowNotification(ViewModel.ErrorMessage, InfoBarSeverity.Error);
                            HasError = true;
                        }
                    }
                    else
                    {
                        HasError = false;
                    }
                }
                else if (e.PropertyName == nameof(ViewModel.HasResults) || e.PropertyName == nameof(ViewModel.IsSearching))
                {
                    ShowNoResults = !ViewModel.IsSearching && !ViewModel.HasResults && !string.IsNullOrEmpty(ViewModel.SearchQuery);
                }
                else if (e.PropertyName == nameof(ViewModel.Playlists))
                {
                    // Update playlists on all visible SongCards
                    UpdateAllSongCardPlaylists();
                }
            });
        }

        private void SearchTextBox_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                if (!string.IsNullOrWhiteSpace(ViewModel?.SearchQuery))
                {
                    ViewModel?.SearchCommand.Execute(null);
                }
                e.Handled = true;
            }
        }

        private void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.SearchCommand.Execute(null);
        }

        private void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton button && button.Tag is string filter)
            {
                ViewModel?.ChangeFilterCommand.Execute(filter);
            }
        }

        public bool IsFilterSelected(string filter)
        {
            return ViewModel?.SelectedFilter == filter;
        }

        private void SongCard_PlayRequested(object sender, Song song)
        {
            ViewModel?.PlaySongCommand.Execute(song);
        }

        private void SongCard_AddToFavoritesRequested(object sender, Song song)
        {
            ViewModel?.AddToFavoritesCommand.Execute(song);
        }

        private void SongCard_AddToPlaylistRequested(object sender, (Song Song, Playlist Playlist) parameter)
        {
            if (ViewModel?.AddSongToPlaylistCommand != null)
            {
                ViewModel.AddSongToPlaylistCommand.Execute(parameter);
            }
        }

        private void ShowNotification(string message, InfoBarSeverity severity)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                var infoBar = this.FindName("NotificationInfoBar") as InfoBar;
                if (infoBar != null)
                {
                    infoBar.Message = message;
                    infoBar.Severity = severity;
                    infoBar.IsOpen = true;

                    // Auto-close after 3 seconds
                    var timer = DispatcherQueue.CreateTimer();
                    timer.Interval = TimeSpan.FromSeconds(3);
                    timer.Tick += (s, e) =>
                    {
                        infoBar.IsOpen = false;
                        timer.Stop();
                    };
                    timer.Start();
                }
            });
        }

        private void SongCard_DownloadRequested(object sender, Song song)
        {
            ViewModel?.DownloadSongCommand.Execute(song);
        }

        private void ResultsRepeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
        {
            // Set the Playlists property on each SongCard when it's prepared
            if (args.Element is MetroWinList.Components.SongCard songCard && ViewModel != null)
            {
                songCard.Playlists = ViewModel.Playlists;
            }
        }

        private void UpdateAllSongCardPlaylists()
        {
            // Update playlists on all currently rendered SongCards
            if (ResultsRepeater == null || ViewModel == null) return;

            for (int i = 0; i < ViewModel.SearchResults.Count; i++)
            {
                var element = ResultsRepeater.TryGetElement(i);
                if (element is MetroWinList.Components.SongCard songCard)
                {
                    songCard.Playlists = ViewModel.Playlists;
                }
            }
        }

        private void CardsViewButton_Click(object sender, RoutedEventArgs e)
        {
            ShowCardsView = Visibility.Visible;
            ShowTableView = Visibility.Collapsed;
            ShowCarouselView = Visibility.Collapsed;
            UpdateViewButtonStyles();
        }

        private void TableViewButton_Click(object sender, RoutedEventArgs e)
        {
            ShowCardsView = Visibility.Collapsed;
            ShowTableView = Visibility.Visible;
            ShowCarouselView = Visibility.Collapsed;
            UpdateViewButtonStyles();
        }

        private void CarouselViewButton_Click(object sender, RoutedEventArgs e)
        {
            ShowCardsView = Visibility.Collapsed;
            ShowTableView = Visibility.Collapsed;
            ShowCarouselView = Visibility.Visible;
            UpdateViewButtonStyles();
        }

        private void UpdateViewButtonStyles()
        {
            if (CardsViewButton == null || TableViewButton == null || CarouselViewButton == null)
                return;

            CardsViewButton.Style = ShowCardsView == Visibility.Visible
                ? Application.Current.Resources["AccentButtonStyle"] as Style
                : null;

            TableViewButton.Style = ShowTableView == Visibility.Visible
                ? Application.Current.Resources["AccentButtonStyle"] as Style
                : null;

            CarouselViewButton.Style = ShowCarouselView == Visibility.Visible
                ? Application.Current.Resources["AccentButtonStyle"] as Style
                : null;
        }
    }
}
