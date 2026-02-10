using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using MetroWinListDb.Models;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.ViewModels
{
    public partial class AiRecommendationsViewModel : ObservableObject
    {
        private readonly AiRecommendationsService _aiService;
        private readonly IDbAiRecommendationsService _dbRecommendationsService;
        private readonly PythonWorkerService _pythonWorker;
        private readonly IDbSongsService _songsService;
        private readonly PlaybackService _playbackService;

        [ObservableProperty]
        private ObservableCollection<AiRecommendationItemViewModel> _libraryRecommendations = [];

        [ObservableProperty]
        private ObservableCollection<AiRecommendationItemViewModel> _similarRecommendations = [];

        [ObservableProperty]
        private bool _isLoadingLibrary;

        [ObservableProperty]
        private bool _isLoadingSimilar;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private string _apiKey = string.Empty;

        [ObservableProperty]
        private bool _hasApiKey;

        [ObservableProperty]
        private string _youtubeUrl = string.Empty;

        [ObservableProperty]
        private bool _showApiKeySetup;

        public AiRecommendationsViewModel(
            AiRecommendationsService aiService,
            IDbAiRecommendationsService dbRecommendationsService,
            PythonWorkerService pythonWorker,
            IDbSongsService songsService,
            PlaybackService playbackService)
        {
            _aiService = aiService;
            _dbRecommendationsService = dbRecommendationsService;
            _pythonWorker = pythonWorker;
            _songsService = songsService;
            _playbackService = playbackService;
        }

        [RelayCommand]
        private async Task InitializeAsync()
        {
            try
            {
                HasApiKey = await _aiService.HasApiKeyAsync();
                ShowApiKeySetup = !HasApiKey;

                if (HasApiKey)
                {
                    var existingApiKey = await _aiService.GetApiKeyAsync();
                    ApiKey = existingApiKey ?? string.Empty;

                    // Load cached recommendations
                    await LoadCachedRecommendationsAsync();
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Initialization error: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task SaveApiKeyAsync()
        {
            if (string.IsNullOrWhiteSpace(ApiKey))
            {
                ErrorMessage = "Please enter a valid API key.";
                return;
            }

            try
            {
                await _aiService.SaveApiKeyAsync(ApiKey.Trim());
                HasApiKey = true;
                ShowApiKeySetup = false;
                ErrorMessage = null;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save API key: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task GetLibraryRecommendationsAsync()
        {
            if (!HasApiKey)
            {
                ShowApiKeySetup = true;
                return;
            }

            IsLoadingLibrary = true;
            ErrorMessage = null;

            try
            {
                LibraryRecommendations.Clear();

                var recommendations = await _aiService.GetLibraryRecommendationsAsync();

                foreach (var rec in recommendations)
                {
                    LibraryRecommendations.Add(new AiRecommendationItemViewModel
                    {
                        Id = rec.Id,
                        Title = rec.Title,
                        Artist = rec.Artist,
                        Reason = rec.Reason,
                        YouTubeQuery = rec.YouTubeQuery,
                        SourceType = rec.SourceType
                    });
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to get recommendations: {ex.Message}";
            }
            finally
            {
                IsLoadingLibrary = false;
            }
        }

        [RelayCommand]
        private async Task GetSimilarSongsAsync()
        {
            if (!HasApiKey)
            {
                ShowApiKeySetup = true;
                return;
            }

            if (string.IsNullOrWhiteSpace(YoutubeUrl))
            {
                ErrorMessage = "Please enter a YouTube URL.";
                return;
            }

            IsLoadingSimilar = true;
            ErrorMessage = null;

            try
            {
                SimilarRecommendations.Clear();

                var recommendations = await _aiService.GetSimilarSongsAsync(YoutubeUrl.Trim());

                foreach (var rec in recommendations)
                {
                    SimilarRecommendations.Add(new AiRecommendationItemViewModel
                    {
                        Id = rec.Id,
                        Title = rec.Title,
                        Artist = rec.Artist,
                        Reason = rec.Reason,
                        YouTubeQuery = rec.YouTubeQuery,
                        SourceType = rec.SourceType
                    });
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to find similar songs: {ex.Message}";
            }
            finally
            {
                IsLoadingSimilar = false;
            }
        }

        [RelayCommand]
        private async Task SearchAndPlayAsync(AiRecommendationItemViewModel item)
        {
            try
            {
                if (string.IsNullOrEmpty(item.YouTubeQuery))
                    return;

                var response = await _pythonWorker.SearchAsync(item.YouTubeQuery, "songs", 1);

                if (response?.Success == true && response.Data.HasValue)
                {
                    var data = response.Data.Value;
                    if (data.ValueKind == System.Text.Json.JsonValueKind.Array && data.GetArrayLength() > 0)
                    {
                        var firstResult = data[0];

                        var videoId = "";
                        if (firstResult.TryGetProperty("videoId", out var vid))
                            videoId = vid.GetString() ?? "";

                        var title = "";
                        if (firstResult.TryGetProperty("title", out var t))
                            title = t.GetString() ?? "";

                        var artistName = "";
                        if (firstResult.TryGetProperty("artists", out var artists) &&
                            artists.ValueKind == System.Text.Json.JsonValueKind.Array &&
                            artists.GetArrayLength() > 0)
                        {
                            if (artists[0].TryGetProperty("name", out var an))
                                artistName = an.GetString() ?? "";
                        }

                        var albumName = "";
                        if (firstResult.TryGetProperty("album", out var album) &&
                            album.ValueKind == System.Text.Json.JsonValueKind.Object)
                        {
                            if (album.TryGetProperty("name", out var abn))
                                albumName = abn.GetString() ?? "";
                        }

                        var duration = "";
                        if (firstResult.TryGetProperty("duration", out var dur))
                            duration = dur.GetString() ?? "";

                        var thumbnailUrl = "";
                        if (firstResult.TryGetProperty("thumbnails", out var thumbs) &&
                            thumbs.ValueKind == System.Text.Json.JsonValueKind.Array &&
                            thumbs.GetArrayLength() > 0)
                        {
                            if (thumbs[0].TryGetProperty("url", out var tu))
                                thumbnailUrl = tu.GetString() ?? "";
                        }

                        if (!string.IsNullOrEmpty(videoId))
                        {
                            var song = new Song
                            {
                                Id = Guid.NewGuid().ToString(),
                                VideoId = videoId,
                                Title = title,
                                Duration = duration,
                                Artists = [new MetroWinListDb.Enums.Artist { Name = artistName }],
                                Album = new MetroWinListDb.Enums.Album { Name = albumName },
                                Thumbnails = string.IsNullOrEmpty(thumbnailUrl) 
                                    ? [] 
                                    : [new MetroWinListDb.Enums.Thumbnail { Url = thumbnailUrl }]
                            };

                            await _songsService.GetOrCreateSongAsync(song);
                            await _playbackService.PlaySongAsync(song);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ClearLibraryRecommendationsAsync()
        {
            try
            {
                await _dbRecommendationsService.ClearRecommendationsBySourceTypeAsync("library");
                LibraryRecommendations.Clear();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ClearSimilarRecommendationsAsync()
        {
            try
            {
                await _dbRecommendationsService.ClearRecommendationsBySourceTypeAsync("similar");
                SimilarRecommendations.Clear();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear: {ex.Message}";
            }
        }

        private async Task LoadCachedRecommendationsAsync()
        {
            try
            {
                var libraryRecs = await _dbRecommendationsService.GetRecommendationsBySourceTypeAsync("library");
                foreach (var rec in libraryRecs)
                {
                    LibraryRecommendations.Add(new AiRecommendationItemViewModel
                    {
                        Id = rec.Id,
                        Title = rec.Title,
                        Artist = rec.Artist,
                        Reason = rec.Reason,
                        YouTubeQuery = rec.YouTubeQuery,
                        SourceType = rec.SourceType
                    });
                }

                var similarRecs = await _dbRecommendationsService.GetRecommendationsBySourceTypeAsync("similar");
                foreach (var rec in similarRecs)
                {
                    SimilarRecommendations.Add(new AiRecommendationItemViewModel
                    {
                        Id = rec.Id,
                        Title = rec.Title,
                        Artist = rec.Artist,
                        Reason = rec.Reason,
                        YouTubeQuery = rec.YouTubeQuery,
                        SourceType = rec.SourceType
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AiRecommendationsVM] Failed to load cached: {ex.Message}");
            }
        }
    }

    public partial class AiRecommendationItemViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _id = string.Empty;

        [ObservableProperty]
        private string _title = string.Empty;

        [ObservableProperty]
        private string _artist = string.Empty;

        [ObservableProperty]
        private string _reason = string.Empty;

        [ObservableProperty]
        private string _youTubeQuery = string.Empty;

        [ObservableProperty]
        private string _sourceType = string.Empty;
    }
}
