using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.ViewModels
{
    public partial class PlayHistoryViewModel : ObservableObject
    {
        private readonly IDbPlayHistoryService _playHistoryService;
        private readonly IDbSongsService _songsService;
        private readonly PlaybackService _playbackService;

        [ObservableProperty]
        private ObservableCollection<PlayHistoryItemViewModel> _historyItems = [];

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private int _totalSongs;

        [ObservableProperty]
        private int _totalPlays;

        [ObservableProperty]
        private DateTimeOffset? _filterStartDate;

        [ObservableProperty]
        private DateTimeOffset? _filterEndDate;

        [ObservableProperty]
        private string _sortBy = "MostPlayed";

        public PlayHistoryViewModel(
            IDbPlayHistoryService playHistoryService,
            IDbSongsService songsService,
            PlaybackService playbackService)
        {
            _playHistoryService = playHistoryService;
            _songsService = songsService;
            _playbackService = playbackService;
        }

        [RelayCommand]
        private async Task LoadHistoryAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                HistoryItems.Clear();

                List<PlayHistory> historyRecords;

                if (FilterStartDate.HasValue && FilterEndDate.HasValue)
                {
                    historyRecords = await _playHistoryService.GetPlayHistoryByDateRangeAsync(
                        FilterStartDate.Value.DateTime,
                        FilterEndDate.Value.DateTime);
                }
                else
                {
                    historyRecords = await _playHistoryService.GetAllPlayHistoryAsync();
                }

                foreach (var record in historyRecords)
                {
                    var song = await _songsService.GetSongByIdAsync(record.SongId);

                    var item = new PlayHistoryItemViewModel
                    {
                        Id = record.Id,
                        SongId = record.SongId,
                        VideoId = record.VideoId,
                        SongTitle = song?.Title ?? "Unknown",
                        Artist = song?.Artists?.FirstOrDefault()?.Name ?? "Unknown Artist",
                        Album = song?.Album?.Name ?? "",
                        ThumbnailUrl = song?.Thumbnails?.FirstOrDefault()?.Url ?? "",
                        ListeningTimes = record.ListeningTimes,
                        FirstPlayedAt = record.FirstPlayedAt,
                        LastPlayedAt = record.LastPlayedAt
                    };

                    HistoryItems.Add(item);
                }

                SortHistory();
                UpdateStats();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load play history: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task PlaySongAsync(PlayHistoryItemViewModel historyItem)
        {
            try
            {
                var song = await _songsService.GetSongByIdAsync(historyItem.SongId);
                if (song != null)
                {
                    await _playbackService.PlaySongAsync(song);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play song: {ex.Message}";
            }
        }

        [RelayCommand]
        private void ApplyDateFilter()
        {
            _ = LoadHistoryAsync();
        }

        [RelayCommand]
        private void ClearDateFilter()
        {
            FilterStartDate = null;
            FilterEndDate = null;
            _ = LoadHistoryAsync();
        }

        [RelayCommand]
        private void ChangeSortOrder(string sortBy)
        {
            SortBy = sortBy;
            SortHistory();
        }

        [RelayCommand]
        private async Task ClearAllHistoryAsync()
        {
            try
            {
                await _playHistoryService.ClearAllHistoryAsync();
                
                HistoryItems.Clear();
                UpdateStats();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear history: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ClearHistoryBeforeDateAsync(DateTime date)
        {
            try
            {
                await _playHistoryService.ClearHistoryBeforeAsync(date);
                
                var itemsToRemove = HistoryItems.Where(h => h.LastPlayedAt < date).ToList();
                foreach (var item in itemsToRemove)
                {
                    HistoryItems.Remove(item);
                }

                UpdateStats();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear old history: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlayMostPlayedAsync()
        {
            try
            {
                var topSongs = HistoryItems
                    .OrderByDescending(h => h.ListeningTimes)
                    .Take(50)
                    .ToList();

                var songs = new System.Collections.Generic.List<Song>();
                foreach (var historyItem in topSongs)
                {
                    var song = await _songsService.GetSongByIdAsync(historyItem.SongId);
                    if (song != null)
                    {
                        songs.Add(song);
                    }
                }

                if (songs.Count > 0)
                {
                    await _playbackService.PlaySongsAsync(songs);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play most played songs: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlayRecentAsync()
        {
            try
            {
                var recentSongs = HistoryItems
                    .OrderByDescending(h => h.LastPlayedAt)
                    .Take(50)
                    .ToList();

                var songs = new System.Collections.Generic.List<Song>();
                foreach (var historyItem in recentSongs)
                {
                    var song = await _songsService.GetSongByIdAsync(historyItem.SongId);
                    if (song != null)
                    {
                        songs.Add(song);
                    }
                }

                if (songs.Count > 0)
                {
                    await _playbackService.PlaySongsAsync(songs);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play recent songs: {ex.Message}";
            }
        }

        private void SortHistory()
        {
            var sorted = SortBy switch
            {
                "MostPlayed" => HistoryItems.OrderByDescending(h => h.ListeningTimes).ToList(),
                "RecentlyPlayed" => HistoryItems.OrderByDescending(h => h.LastPlayedAt).ToList(),
                "FirstPlayed" => HistoryItems.OrderBy(h => h.FirstPlayedAt).ToList(),
                "Title" => HistoryItems.OrderBy(h => h.SongTitle).ToList(),
                _ => HistoryItems.ToList()
            };

            HistoryItems.Clear();
            foreach (var item in sorted)
            {
                HistoryItems.Add(item);
            }
        }

        private void UpdateStats()
        {
            TotalSongs = HistoryItems.Count;
            TotalPlays = HistoryItems.Sum(h => h.ListeningTimes);
        }

        private void OnFilterStartDateChanged(DateTime? value)
        {
            if (value.HasValue && !FilterEndDate.HasValue)
            {
                FilterEndDate = DateTime.Now;
            }
        }
    }

    public partial class PlayHistoryItemViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _id = string.Empty;

        [ObservableProperty]
        private string _songId = string.Empty;

        [ObservableProperty]
        private string _videoId = string.Empty;

        [ObservableProperty]
        private string _songTitle = string.Empty;

        [ObservableProperty]
        private string _artist = string.Empty;

        [ObservableProperty]
        private string _album = string.Empty;

        [ObservableProperty]
        private int _listeningTimes;

        [ObservableProperty]
        private DateTime _firstPlayedAt;

        [ObservableProperty]
        private DateTime _lastPlayedAt;

        [ObservableProperty]
        private string _thumbnailUrl = string.Empty;
    }
}
