using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.ViewModels
{
    public partial class YouTubeLinkViewModel : ObservableObject
    {
        private readonly PythonWorkerService _pythonWorker;
        private readonly PlaybackService _playbackService;
        private readonly IDbSongsService _songsService;
        private readonly IDbDownloadsService _downloadsService;

        [ObservableProperty]
        private string _url = string.Empty;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private string? _contentType;  // "video" or "playlist"

        // Video properties
        [ObservableProperty]
        private string? _videoTitle;

        [ObservableProperty]
        private string? _videoUploader;

        [ObservableProperty]
        private string? _videoDuration;

        [ObservableProperty]
        private string? _videoViews;

        [ObservableProperty]
        private string? _videoThumbnail;

        [ObservableProperty]
        private string? _videoId;

        // Playlist properties
        [ObservableProperty]
        private string? _playlistTitle;

        [ObservableProperty]
        private int _playlistVideoCount;

        [ObservableProperty]
        private ObservableCollection<PlaylistVideoItem> _playlistVideos = [];

        public YouTubeLinkViewModel(
            PythonWorkerService pythonWorker,
            PlaybackService playbackService,
            IDbSongsService songsService,
            IDbDownloadsService downloadsService)
        {
            _pythonWorker = pythonWorker;
            _playbackService = playbackService;
            _songsService = songsService;
            _downloadsService = downloadsService;
        }

        [RelayCommand]
        private async Task LoadUrlAsync()
        {
            if (string.IsNullOrWhiteSpace(Url))
            {
                ErrorMessage = "Please enter a valid URL";
                return;
            }

            IsLoading = true;
            ErrorMessage = null;
            ContentType = null;

            try
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.LoadUrlAsync] Loading URL: {Url}");
                var response = await _pythonWorker.GetUrlInfoAsync(Url);

                if (response.Success && response.Data.HasValue)
                {
                    var data = response.Data.Value;
                    var type = data.GetProperty("type").GetString();

                    ContentType = type;

                    if (type == "video")
                    {
                        LoadVideoInfo(data);
                    }
                    else if (type == "playlist")
                    {
                        LoadPlaylistInfo(data);
                    }
                }
                else
                {
                    ErrorMessage = response.Error ?? "Failed to load URL information";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.LoadUrlAsync] ERROR: {ex.Message}");
                ErrorMessage = $"Error loading URL: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void LoadVideoInfo(JsonElement data)
        {
            VideoId = data.GetProperty("id").GetString();
            VideoTitle = data.GetProperty("title").GetString();
            VideoUploader = data.GetProperty("uploader").GetString();
            
            var duration = data.GetProperty("duration").GetInt32();
            VideoDuration = FormatDuration(duration);
            
            var views = data.GetProperty("view_count").GetInt64();
            VideoViews = $"{views:N0} views";
            
            VideoThumbnail = data.GetProperty("thumbnail").GetString();

            Debug.WriteLine($"[YouTubeLinkViewModel.LoadVideoInfo] Loaded video: {VideoTitle}");
        }

        private void LoadPlaylistInfo(JsonElement data)
        {
            PlaylistTitle = data.GetProperty("title").GetString();
            PlaylistVideoCount = data.GetProperty("video_count").GetInt32();

            PlaylistVideos.Clear();
            var videos = data.GetProperty("videos");
            int index = 1;

            foreach (var video in videos.EnumerateArray())
            {
                var item = new PlaylistVideoItem
                {
                    Index = index++,
                    Id = video.GetProperty("id").GetString() ?? "",
                    Title = video.GetProperty("title").GetString() ?? "",
                    Duration = FormatDuration(video.GetProperty("duration").GetInt32()),
                    Uploader = video.GetProperty("uploader").GetString() ?? ""
                };
                PlaylistVideos.Add(item);
            }

            Debug.WriteLine($"[YouTubeLinkViewModel.LoadPlaylistInfo] Loaded playlist: {PlaylistTitle} ({PlaylistVideoCount} videos)");
        }

        [RelayCommand]
        private async Task StreamVideoAsync()
        {
            if (string.IsNullOrEmpty(VideoId))
                return;

            try
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.StreamVideoAsync] Getting stream URL for video: {VideoId}");
                var response = await _pythonWorker.GetStreamUrlAsync(VideoId);

                if (response.Success && response.Data.HasValue)
                {
                    var data = response.Data.Value;
                    var streamUrl = data.GetProperty("stream_url").GetString();
                    
                    if (!string.IsNullOrEmpty(streamUrl))
                    {
                        // Create a song object for playback
                        var song = new Song
                        {
                            Id = Guid.NewGuid().ToString(),
                            VideoId = VideoId ?? "",
                            Title = VideoTitle ?? "Unknown",
                            Duration = VideoDuration ?? "0:00"
                        };

                        // Extract HTTP headers from the response
                        Dictionary<string, string>? httpHeaders = null;
                        if (data.TryGetProperty("http_headers", out var headersElement))
                        {
                            httpHeaders = new Dictionary<string, string>();
                            foreach (var prop in headersElement.EnumerateObject())
                            {
                                httpHeaders[prop.Name] = prop.Value.GetString() ?? "";
                            }
                            Debug.WriteLine($"[YouTubeLinkViewModel.StreamVideoAsync] Extracted {httpHeaders.Count} HTTP headers");
                        }

                        Debug.WriteLine($"[YouTubeLinkViewModel.StreamVideoAsync] Playing from stream URL with headers");
                        await _playbackService.PlayFromStreamUrlAsync(song, streamUrl, httpHeaders);
                        Debug.WriteLine($"[YouTubeLinkViewModel.StreamVideoAsync] Started playback");
                    }
                }
                else
                {
                    ErrorMessage = response.Error ?? "Failed to get stream URL";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.StreamVideoAsync] ERROR: {ex.Message}");
                ErrorMessage = $"Error streaming video: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DownloadVideoAsync()
        {
            if (string.IsNullOrEmpty(VideoId))
                return;

            try
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.DownloadVideoAsync] Starting download for video: {VideoId}");

                // Create song entry in database
                var song = new Song
                {
                    Id = Guid.NewGuid().ToString(),
                    VideoId = VideoId ?? "",
                    Title = VideoTitle ?? "Unknown",
                    Duration = VideoDuration ?? "0:00"
                };

                var dbSong = await _songsService.GetOrCreateSongAsync(song);

                // Create download record
                var download = new DownloadedSong
                {
                    Id = Guid.NewGuid().ToString(),
                    SongId = dbSong.Id,
                    VideoId = VideoId ?? "",
                    Status = DownloadStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };

                await _downloadsService.GetOrCreateDownloadAsync(download);

                // Start download
                var response = await _pythonWorker.DownloadAsync(VideoId);

                if (response.Success)
                {
                    ErrorMessage = "SUCCESS:Video download started successfully";
                }
                else
                {
                    ErrorMessage = $"ERROR:{response.Error ?? "Download failed"}";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.DownloadVideoAsync] ERROR: {ex.Message}");
                ErrorMessage = $"ERROR:Download error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task StreamPlaylistAsync()
        {
            if (!PlaylistVideos.Any())
                return;

            try
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.StreamPlaylistAsync] Streaming playlist with {PlaylistVideos.Count} videos");

                var songs = PlaylistVideos.Select(v => new Song
                {
                    Id = Guid.NewGuid().ToString(),
                    VideoId = v.Id,
                    Title = v.Title,
                    Duration = v.Duration
                }).ToList();

                await _playbackService.PlaySongsAsync(songs);
                Debug.WriteLine($"[YouTubeLinkViewModel.StreamPlaylistAsync] Started playlist playback");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.StreamPlaylistAsync] ERROR: {ex.Message}");
                ErrorMessage = $"Error streaming playlist: {ex.Message}";
            }
        }

        public async Task DownloadPlaylistRangeAsync(int startIndex, int endIndex)
        {
            try
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.DownloadPlaylistRangeAsync] Downloading playlist range: {startIndex}-{endIndex}");

                var response = await _pythonWorker.DownloadPlaylistAsync(Url, startIndex, endIndex);

                if (response.Success)
                {
                    ErrorMessage = $"SUCCESS:Playlist download started ({endIndex - startIndex + 1} videos)";
                }
                else
                {
                    ErrorMessage = $"ERROR:{response.Error ?? "Download failed"}";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[YouTubeLinkViewModel.DownloadPlaylistRangeAsync] ERROR: {ex.Message}");
                ErrorMessage = $"ERROR:Download error: {ex.Message}";
            }
        }

        private string FormatDuration(int seconds)
        {
            if (seconds <= 0)
                return "0:00";

            var timeSpan = TimeSpan.FromSeconds(seconds);
            if (timeSpan.TotalHours >= 1)
                return $"{(int)timeSpan.TotalHours}:{timeSpan.Minutes:D2}:{timeSpan.Seconds:D2}";
            else
                return $"{timeSpan.Minutes}:{timeSpan.Seconds:D2}";
        }
    }

    public class PlaylistVideoItem
    {
        public int Index { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Duration { get; set; } = string.Empty;
        public string Uploader { get; set; } = string.Empty;
    }
}
