using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using Microsoft.UI.Xaml;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;
using System.Diagnostics;

namespace MetroWinList.ViewModels
{
    public partial class DownloadsViewModel : ObservableObject
    {
        private readonly IDbDownloadsService _downloadsService;
        private readonly IDbSongsService _songsService;
        private readonly PlaybackService _playbackService;
        private readonly PythonWorkerService _pythonWorker;

        [ObservableProperty]
        private ObservableCollection<DownloadedSongViewModel> _downloads = [];

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private int _totalDownloads;

        [ObservableProperty]
        private int _completedDownloads;

        public DownloadsViewModel(
            IDbDownloadsService downloadsService,
            IDbSongsService songsService,
            PlaybackService playbackService,
            PythonWorkerService pythonWorker)
        {
            _downloadsService = downloadsService;
            _songsService = songsService;
            _playbackService = playbackService;
            _pythonWorker = pythonWorker;

            _pythonWorker.DownloadProgressChanged += OnDownloadProgressChanged;
        }

        [RelayCommand]
        private async Task LoadDownloadsAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                Downloads.Clear();

                var allDownloads = await _downloadsService.GetAllDownloadsAsync();

                foreach (var download in allDownloads)
                {
                    Debug.WriteLine(download);

                    var song = await _songsService.GetSongByIdAsync(download.SongId);
                    
                    var downloadVm = new DownloadedSongViewModel
                    {
                        Id = download.Id,
                        SongId = download.SongId,
                        VideoId = download.VideoId,
                        Status = download.Status,
                        SongTitle = song?.Title ?? "Unknown Song",
                        Progress = download.Status == DownloadStatus.Completed ? 100 : 0,
                        CreatedAt = download.CreatedAt,
                        CompletedAt = download.CompletedAt
                    };

                    Downloads.Add(downloadVm);
                }

                UpdateStats();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load downloads: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task PlaySongAsync(DownloadedSongViewModel downloadVm)
        {
            try
            {
                var song = await _songsService.GetSongByIdAsync(downloadVm.SongId);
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
        private async Task PlayAllAsync()
        {
            try
            {
                var completedDownloads = Downloads
                    .Where(d => d.Status == DownloadStatus.Completed)
                    .ToList();

                if (completedDownloads.Count == 0)
                {
                    ErrorMessage = "No completed downloads to play";
                    return;
                }

                var songs = new System.Collections.Generic.List<Song>();
                foreach (var download in completedDownloads)
                {
                    var song = await _songsService.GetSongByIdAsync(download.SongId);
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
                ErrorMessage = $"Failed to play downloads: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DownloadSongAsync(Song song)
        {
            try
            {
                var existingDownload = await _downloadsService.GetDownloadBySongVideoIdAsync(song.VideoId);
                if (existingDownload != null && existingDownload.Status == DownloadStatus.Completed)
                {
                    ErrorMessage = "Song already downloaded";
                    return;
                }

                var download = new DownloadedSong
                {
                    Id = Guid.NewGuid().ToString(),
                    SongId = song.Id,
                    VideoId = song.VideoId,
                    Status = DownloadStatus.Downloading,
                    CreatedAt = DateTime.UtcNow
                };

                await _downloadsService.GetOrCreateDownloadAsync(download);

                var downloadVm = new DownloadedSongViewModel
                {
                    Id = download.Id,
                    SongId = download.SongId,
                    VideoId = download.VideoId,
                    Status = download.Status,
                    SongTitle = song.Title,
                    Progress = 0
                };

                Downloads.Add(downloadVm);
                UpdateStats();

                await _pythonWorker.DownloadAsync(song.VideoId);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to start download: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DeleteDownloadAsync(DownloadedSongViewModel downloadVm)
        {
            try
            {
                var download = await _downloadsService.GetDownloadBySongIdAsync(downloadVm.SongId);
                if (download != null)
                {
                    await _downloadsService.DeleteDownloadAsync(download.Id);
                }

                Downloads.Remove(downloadVm);
                UpdateStats();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to delete download: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task RetryDownloadAsync(DownloadedSongViewModel downloadVm)
        {
            try
            {
                var song = await _songsService.GetSongByIdAsync(downloadVm.SongId);
                if (song == null)
                {
                    ErrorMessage = "Song not found";
                    return;
                }

                downloadVm.Status = DownloadStatus.Downloading;
                downloadVm.Progress = 0;
                
                await _downloadsService.UpdateDownloadStatusAsync(downloadVm.VideoId, DownloadStatus.Downloading);
                await _pythonWorker.DownloadAsync(downloadVm.VideoId);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to retry download: {ex.Message}";
            }
        }

        private void OnDownloadProgressChanged(object? sender, DownloadProgressEventArgs e)
        {
            var download = Downloads.FirstOrDefault(d => d.VideoId == e.RequestId);
            if (download != null)
            {
                download.Progress = e.ProgressPercentage;
                
                if (e.Type == "finished")
                {
                    download.Status = DownloadStatus.Completed;
                    download.CompletedAt = DateTime.UtcNow;
                    
                    _ = Task.Run(async () =>
                    {
                        await _downloadsService.UpdateDownloadStatusAsync(e.RequestId, DownloadStatus.Completed);
                    });
                    
                    UpdateStats();
                }
            }
        }

        private void UpdateStats()
        {
            TotalDownloads = Downloads.Count;
            CompletedDownloads = Downloads.Count(d => d.Status == DownloadStatus.Completed);
        }
    }

    public partial class DownloadedSongViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _id = string.Empty;

        [ObservableProperty]
        private string _songId = string.Empty;

        [ObservableProperty]
        private string _videoId = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsDownloading))]
        [NotifyPropertyChangedFor(nameof(IsFailed))]
        private DownloadStatus _status;

        [ObservableProperty]
        private string _songTitle = string.Empty;

        [ObservableProperty]
        private double _progress;

        [ObservableProperty]
        private DateTime _createdAt;

        [ObservableProperty]
        private DateTime _completedAt;

        public Visibility IsDownloading => Status == DownloadStatus.Downloading ? Visibility.Visible : Visibility.Collapsed;
        public Visibility IsFailed => Status == DownloadStatus.Failed ? Visibility.Visible : Visibility.Collapsed;
    }
}
