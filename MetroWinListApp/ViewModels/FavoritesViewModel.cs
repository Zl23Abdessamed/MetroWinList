using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.ViewModels
{
    public partial class FavoritesViewModel : ObservableObject
    {
        private readonly IDbFavoriteSongsService _favoritesService;
        private readonly IDbSongsService _songsService;
        private readonly IDbDownloadsService _downloadsService;
        private readonly PlaybackService _playbackService;
        private readonly PythonWorkerService _pythonWorker;

        [ObservableProperty]
        private ObservableCollection<Song> _favoriteSongs = [];

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private int _totalFavorites;

        public FavoritesViewModel(
            IDbFavoriteSongsService favoritesService,
            IDbSongsService songsService,
            IDbDownloadsService downloadsService,
            PlaybackService playbackService,
            PythonWorkerService pythonWorker)
        {
            _favoritesService = favoritesService;
            _songsService = songsService;
            _downloadsService = downloadsService;
            _playbackService = playbackService;
            _pythonWorker = pythonWorker;
        }

        [RelayCommand]
        private async Task LoadFavoritesAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                FavoriteSongs.Clear();

                var allFavorites = await _favoritesService.GetAllFavoriteSongsAsync();

                foreach (var favorite in allFavorites)
                {
                    var song = await _songsService.GetSongByIdAsync(favorite.SongId);
                    if (song != null)
                    {
                        FavoriteSongs.Add(song);
                    }
                }

                TotalFavorites = FavoriteSongs.Count;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load favorites: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task AddToFavoritesAsync(Song song)
        {
            try
            {
                var isAlreadyFavorite = await _favoritesService.IsSongFavoriteAsync(song.Id);
                if (isAlreadyFavorite)
                {
                    ErrorMessage = "Song is already in favorites";
                    return;
                }

                var favorite = new FavoriteSong
                {
                    Id = Guid.NewGuid().ToString(),
                    SongId = song.Id,
                    AddedAt = DateTime.UtcNow
                };

                await _favoritesService.GetOrCreateFavoriteSongAsync(favorite);
                FavoriteSongs.Add(song);
                TotalFavorites = FavoriteSongs.Count;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to add to favorites: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task RemoveFromFavoritesAsync(Song song)
        {
            try
            {
                await _favoritesService.DeleteFavoriteSongBySongIdAsync(song.Id);
                FavoriteSongs.Remove(song);
                TotalFavorites = FavoriteSongs.Count;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to remove from favorites: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ToggleFavoriteAsync(Song song)
        {
            try
            {
                var isAlreadyFavorite = await _favoritesService.IsSongFavoriteAsync(song.Id);
                
                if (isAlreadyFavorite)
                {
                    await RemoveFromFavoritesAsync(song);
                }
                else
                {
                    await AddToFavoritesAsync(song);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to toggle favorite: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlaySongAsync(Song song)
        {
            try
            {
                await _playbackService.PlaySongAsync(song);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play song: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlayAllAsync()
        {
            if (FavoriteSongs.Count == 0)
            {
                ErrorMessage = "No favorites to play";
                return;
            }

            try
            {
                await _playbackService.PlaySongsAsync(FavoriteSongs.ToList());
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play favorites: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ShufflePlayAsync()
        {
            if (FavoriteSongs.Count == 0)
            {
                ErrorMessage = "No favorites to shuffle";
                return;
            }

            try
            {
                var shuffled = FavoriteSongs.OrderBy(_ => Guid.NewGuid()).ToList();
                await _playbackService.PlaySongsAsync(shuffled);
                _playbackService.IsShuffle = true;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to shuffle play favorites: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DownloadSongAsync(Song song)
        {
            try
            {
                var existingDownload = await _downloadsService.GetDownloadBySongVideoIdAsync(song.VideoId);
                if (existingDownload != null)
                {
                    ErrorMessage = "Song is already downloaded";
                    return;
                }

                var dbSong = await _songsService.GetOrCreateSongAsync(song);

                var downloadedSong = new DownloadedSong
                {
                    Id = Guid.NewGuid().ToString(),
                    SongId = dbSong.Id,
                    VideoId = song.VideoId,
                    Status = DownloadStatus.Pending,
                    CreatedAt = DateTime.UtcNow,
                    CompletedAt = DateTime.MinValue
                };

                await _downloadsService.GetOrCreateDownloadAsync(downloadedSong);

                var response = await _pythonWorker.DownloadAsync(song.VideoId);

                if (response.Success)
                {
                    ErrorMessage = null; // Clear any previous errors
                }
                else
                {
                    ErrorMessage = $"Download failed: {response.Error}";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to download song: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ClearAllFavoritesAsync()
        {
            try
            {
                foreach (var song in FavoriteSongs.ToList())
                {
                    await _favoritesService.DeleteFavoriteSongBySongIdAsync(song.Id);
                }

                FavoriteSongs.Clear();
                TotalFavorites = 0;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear favorites: {ex.Message}";
            }
        }

        public async Task<bool> IsFavoriteAsync(string songId)
        {
            try
            {
                return await _favoritesService.IsSongFavoriteAsync(songId);
            }
            catch
            {
                return false;
            }
        }
    }
}
