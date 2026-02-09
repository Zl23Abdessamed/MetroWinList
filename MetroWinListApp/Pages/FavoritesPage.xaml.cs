using MetroWinListDb.Models;
using MetroWinList.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.ComponentModel;

namespace MetroWinList.Pages
{
    public sealed partial class FavoritesPage : Page, INotifyPropertyChanged
    {
        public FavoritesViewModel ViewModel { get; set; } = null!;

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

        private bool _hasFavorites;
        public bool HasFavorites
        {
            get => _hasFavorites;
            set
            {
                if (_hasFavorites != value)
                {
                    _hasFavorites = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasFavorites)));
                }
            }
        }

        public FavoritesPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is FavoritesViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;

                _ = ViewModel.LoadFavoritesCommand.ExecuteAsync(null);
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
                else if (e.PropertyName == nameof(ViewModel.TotalFavorites))
                {
                    ShowEmptyState = ViewModel.TotalFavorites == 0 && !ViewModel.IsLoading;
                    HasFavorites = ViewModel.TotalFavorites > 0;
                }
                else if (e.PropertyName == nameof(ViewModel.IsLoading))
                {
                    ShowEmptyState = ViewModel.TotalFavorites == 0 && !ViewModel.IsLoading;
                }
            });
        }

        private void SongCard_PlayRequested(object sender, Song song)
        {
            _ = ViewModel?.PlaySongCommand.ExecuteAsync(song);
        }

        private async void SongCard_RemoveFromFavoritesRequested(object sender, Song song)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = "Remove from Favorites",
                Content = $"Are you sure you want to remove '{song.Title}' from your favorites?",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.RemoveFromFavoritesCommand.ExecuteAsync(song);
            }
        }

        private void SongCard_DownloadRequested(object sender, Song song)
        {
            _ = ViewModel?.DownloadSongCommand.ExecuteAsync(song);
        }
    }
}
