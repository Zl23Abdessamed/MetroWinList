using MetroWinListDb.Models;
using MetroWinList.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.ComponentModel;
using System.Linq;

namespace MetroWinList.Pages
{
    public sealed partial class PlaylistsPage : Page, INotifyPropertyChanged
    {
        public PlaylistsViewModel ViewModel { get; set; } = null!;

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _showEmptyState = true;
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

        private bool _hasSongs;
        public bool HasSongs
        {
            get => _hasSongs;
            set
            {
                if (_hasSongs != value)
                {
                    _hasSongs = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasSongs)));
                }
            }
        }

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

        public PlaylistsPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is PlaylistsViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;

                _ = ViewModel.LoadPlaylistsCommand.ExecuteAsync(null);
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
                if (e.PropertyName == nameof(ViewModel.SelectedPlaylist))
                {
                    ShowEmptyState = ViewModel.SelectedPlaylist == null;
                    HasSongs = ViewModel.SelectedPlaylist != null && ViewModel.PlaylistSongs.Count > 0;
                }
                else if (e.PropertyName == nameof(ViewModel.PlaylistSongs))
                {
                    HasSongs = ViewModel.SelectedPlaylist != null && ViewModel.PlaylistSongs.Count > 0;
                }
                else if (e.PropertyName == nameof(ViewModel.ErrorMessage))
                {
                    HasError = !string.IsNullOrEmpty(ViewModel.ErrorMessage);
                }
            });
        }

        private void PlaylistsListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is PlaylistViewModel playlist)
            {
                _ = ViewModel?.SelectPlaylistCommand.ExecuteAsync(playlist);
            }
        }

        private void SongsTable_SongPlayRequested(object sender, Song song)
        {
            _ = ViewModel?.PlaySongCommand.ExecuteAsync(song);
        }

        private async void SongsTable_SongRemoveRequested(object sender, Song song)
        {
            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = "Remove from Playlist",
                Content = $"Are you sure you want to remove '{song.Title}' from this playlist?",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary)
            {
                await ViewModel.RemoveSongFromPlaylistCommand.ExecuteAsync(song);
            }
        }

        private async void CreatePlaylistButton_Click(object sender, RoutedEventArgs e)
        {
            await PlaylistModalControl.ShowCreateDialogAsync(this.XamlRoot);
        }

        private async void EditPlaylistButton_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedPlaylist != null)
            {
                var playlist = new Playlist
                {
                    Id = ViewModel.SelectedPlaylist.Id,
                    Title = ViewModel.SelectedPlaylist.Title,
                    Description = ViewModel.SelectedPlaylist.Description,
                    CreatedAt = ViewModel.SelectedPlaylist.CreatedAt,
                    UpdatedAt = ViewModel.SelectedPlaylist.UpdatedAt
                };

                await PlaylistModalControl.ShowEditDialogAsync(playlist, this.XamlRoot);
            }
        }

        private async void DeletePlaylistButton_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectedPlaylist != null)
            {
                var playlist = new Playlist
                {
                    Id = ViewModel.SelectedPlaylist.Id,
                    Title = ViewModel.SelectedPlaylist.Title,
                    Description = ViewModel.SelectedPlaylist.Description,
                    CreatedAt = ViewModel.SelectedPlaylist.CreatedAt,
                    UpdatedAt = ViewModel.SelectedPlaylist.UpdatedAt
                };

                await PlaylistModalControl.ShowDeleteDialogAsync(playlist, this.XamlRoot);
            }
        }

        private async void PlaylistModal_PlaylistCreated(object sender, Playlist playlist)
        {
            // Save the playlist to database
            var playlistVm = new PlaylistViewModel
            {
                Id = playlist.Id,
                Title = playlist.Title,
                Description = playlist.Description,
                CreatedAt = playlist.CreatedAt,
                UpdatedAt = playlist.UpdatedAt,
                SongCount = 0
            };

            // Add to database through service
            var dbPlaylistsService = App.Services.GetRequiredService<Services.DbServices.IDbPlaylistsService>();
            await dbPlaylistsService.GetOrCreatePlaylistAsync(playlist);

            // Refresh the list
            await ViewModel.LoadPlaylistsCommand.ExecuteAsync(null);
        }

        private async void PlaylistModal_PlaylistUpdated(object sender, Playlist playlist)
        {
            await ViewModel.UpdatePlaylistCommand.ExecuteAsync(playlist);
        }

        private async void PlaylistModal_PlaylistDeleted(object sender, string playlistId)
        {
            var playlistVm = ViewModel.Playlists.FirstOrDefault(p => p.Id == playlistId);
            if (playlistVm != null)
            {
                await ViewModel.DeletePlaylistCommand.ExecuteAsync(playlistVm);
            }
        }
    }
}
