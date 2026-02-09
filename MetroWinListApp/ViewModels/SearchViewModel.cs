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
using Enums =  MetroWinListDb.Enums;
namespace MetroWinList.ViewModels
{
    public partial class SearchViewModel : ObservableObject
    {
        private readonly PythonWorkerService _pythonWorker;
        private readonly IDbSongsService _songsService;
        private readonly IDbFavoriteSongsService _favoriteSongsService;
        private readonly IDbDownloadsService _downloadsService;
        private readonly IDbPlaylistsService _playlistsService;
        private readonly PlaybackService _playbackService;

        [ObservableProperty]
        private string _searchQuery = string.Empty;

        [ObservableProperty]
        private bool _isSearching;

        [ObservableProperty]
        private bool _hasResults;

        [ObservableProperty]
        private string _selectedFilter = "songs";

        [ObservableProperty]
        private ObservableCollection<Song> _searchResults = [];

        [ObservableProperty]
        private ObservableCollection<Playlist> _playlists = [];

        [ObservableProperty]
        private string? _errorMessage;

        public SearchViewModel(
            PythonWorkerService pythonWorker,
            IDbSongsService songsService,
            IDbFavoriteSongsService favoriteSongsService,
            IDbDownloadsService downloadsService,
            IDbPlaylistsService playlistsService,
            PlaybackService playbackService)
        {
            _pythonWorker = pythonWorker;
            _songsService = songsService;
            _favoriteSongsService = favoriteSongsService;
            _downloadsService = downloadsService;
            _playlistsService = playlistsService;
            _playbackService = playbackService;

            // Load playlists on initialization
            _ = LoadPlaylistsInternalAsync();
        }

        private async Task LoadPlaylistsInternalAsync()
        {
            try
            {
                Debug.WriteLine($"[SearchViewModel.LoadPlaylistsInternalAsync] Starting to load playlists...");
                var allPlaylists = await _playlistsService.GetAllPlaylistsAsync();
                Debug.WriteLine($"[SearchViewModel.LoadPlaylistsInternalAsync] Loaded {allPlaylists.Count} playlists from database");
                
                _playlists.Clear();
                foreach (var playlist in allPlaylists)
                {
                    _playlists.Add(playlist);
                    Debug.WriteLine($"[SearchViewModel.LoadPlaylistsInternalAsync] Added playlist: {playlist.Title}");
                }
                Debug.WriteLine($"[SearchViewModel.LoadPlaylistsInternalAsync] Final Playlists count: {_playlists.Count}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.LoadPlaylistsInternalAsync] ERROR: {ex.Message}");
            }
        }

        [RelayCommand]
        private async Task SearchAsync()
        {
            Debug.WriteLine($"[SearchViewModel] SearchAsync called with query: '{SearchQuery}', filter: '{SelectedFilter}'");
            
            if (string.IsNullOrWhiteSpace(SearchQuery))
            {
                Debug.WriteLine("[SearchViewModel] Empty search query, clearing results");
                SearchResults.Clear();
                HasResults = false;
                return;
            }

            if (IsSearching)
            {
                Debug.WriteLine("[SearchViewModel] Search already in progress, ignoring new request");
                return;
            }

            IsSearching = true;
            ErrorMessage = null;
            Debug.WriteLine($"[SearchViewModel] Starting search request...");

            try
            {
                Debug.WriteLine($"[SearchViewModel] Calling PythonWorkerService.SearchAsync with query: '{SearchQuery}', filter: '{SelectedFilter}', limit: 50");
                var searchStartTime = DateTime.Now;
                var response = await _pythonWorker.SearchAsync(SearchQuery, SelectedFilter, 50);
                var searchDuration = DateTime.Now - searchStartTime;
                Debug.WriteLine($"[SearchViewModel] Search request completed in {searchDuration.TotalSeconds:F2} seconds");

                if (response.Success && response.Data.HasValue)
                {
                    Debug.WriteLine($"[SearchViewModel] Search successful, parsing results...");
                    var parseStartTime = DateTime.Now;
                    var songs = ParseSearchResults(response.Data.Value);
                    var parseDuration = DateTime.Now - parseStartTime;
                    Debug.WriteLine($"[SearchViewModel] Parsed {songs.Count} songs in {parseDuration.TotalMilliseconds:F2}ms");
                    
                    SearchResults.Clear();
                    Debug.WriteLine($"[SearchViewModel] Adding {songs.Count} songs to search results...");
                    foreach (var song in songs)
                    {
                        SearchResults.Add(song);
                    }

                    HasResults = SearchResults.Count > 0;
                    Debug.WriteLine($"[SearchViewModel] Search completed successfully with {SearchResults.Count} results");
                }
                else
                {
                    Debug.WriteLine($"[SearchViewModel] Search failed. Success: {response.Success}, Error: {response.Error ?? "(no error message)"}");
                    ErrorMessage = response.Error ?? "Search failed";
                    HasResults = false;
                }
            }
            catch (TimeoutException timeoutEx)
            {
                Debug.WriteLine($"[SearchViewModel] TIMEOUT ERROR: {timeoutEx.Message}");
                Debug.WriteLine($"[SearchViewModel] Timeout stack trace: {timeoutEx.StackTrace}");
                ErrorMessage = $"Search timeout: Request took too long to complete. Please try again.";
                HasResults = false;
            }
            catch (InvalidOperationException invalidOpEx)
            {
                Debug.WriteLine($"[SearchViewModel] INVALID OPERATION ERROR: {invalidOpEx.Message}");
                Debug.WriteLine($"[SearchViewModel] This usually means Python worker is not running or not ready");
                ErrorMessage = $"Search error: Service not ready. {invalidOpEx.Message}";
                HasResults = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel] GENERAL SEARCH ERROR: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[SearchViewModel] Error stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Debug.WriteLine($"[SearchViewModel] Inner exception: {ex.InnerException.GetType().Name} - {ex.InnerException.Message}");
                }
                ErrorMessage = $"Search error: {ex.Message}";
                HasResults = false;
            }
            finally
            {
                Debug.WriteLine($"[SearchViewModel] Search operation completed. IsSearching set to false");
                IsSearching = false;
            }
        }

        [RelayCommand]
        private async Task PlaySongAsync(Song song)
        {
            Debug.WriteLine($"[SearchViewModel.PlaySongAsync] Attempting to play song: '{song.Title}' (VideoId: {song.VideoId})");
            try
            {
                await _playbackService.PlaySongAsync(song);
                Debug.WriteLine($"[SearchViewModel.PlaySongAsync] Successfully started playback");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.PlaySongAsync] ERROR: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[SearchViewModel.PlaySongAsync] Error stack trace: {ex.StackTrace}");
                ErrorMessage = $"Failed to play song: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlayAllAsync()
        {
            Debug.WriteLine($"[SearchViewModel.PlayAllAsync] Attempting to play all {SearchResults.Count} songs");
            if (SearchResults.Count > 0)
            {
                try
                {
                    await _playbackService.PlaySongsAsync(SearchResults.ToList());
                    Debug.WriteLine($"[SearchViewModel.PlayAllAsync] Successfully queued all songs for playback");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[SearchViewModel.PlayAllAsync] ERROR: {ex.GetType().Name} - {ex.Message}");
                    ErrorMessage = $"Failed to play songs: {ex.Message}";
                }
            }
            else
            {
                Debug.WriteLine($"[SearchViewModel.PlayAllAsync] No songs to play");
            }
        }

        [RelayCommand]
        private void ChangeFilter(string filter)
        {
            Debug.WriteLine($"[SearchViewModel.ChangeFilter] Filter changed from '{SelectedFilter}' to '{filter}'");
            SelectedFilter = filter;
            _ = SearchAsync();
        }

        [RelayCommand]
        private void ClearSearch()
        {
            Debug.WriteLine($"[SearchViewModel.ClearSearch] Clearing search with {SearchResults.Count} results");
            SearchQuery = string.Empty;
            SearchResults.Clear();
            HasResults = false;
            ErrorMessage = null;
        }

        [RelayCommand]
        private async Task AddToFavoritesAsync(Song song)
        {
            Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Adding song to favorites: '{song.Title}' (SongId: {song.Id})");
            try
            {
                var isFavorite = await _favoriteSongsService.IsSongFavoriteAsync(song.Id);
                
                if (isFavorite)
                {
                    Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Song already in favorites, removing...");
                    await _favoriteSongsService.DeleteFavoriteSongBySongIdAsync(song.Id);
                    Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Song removed from favorites");
                }
                else
                {
                    Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Song not in favorites, adding...");
                    
                    var dbSong = await _songsService.GetOrCreateSongAsync(song);
                    
                    var favoriteSong = new FavoriteSong
                    {
                        Id = Guid.NewGuid().ToString(),
                        SongId = dbSong.Id,
                        AddedAt = DateTime.Now
                    };
                    
                    await _favoriteSongsService.GetOrCreateFavoriteSongAsync(favoriteSong);
                    Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Song added to favorites");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] ERROR: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[SearchViewModel.AddToFavoritesAsync] Stack trace: {ex.StackTrace}");
                ErrorMessage = $"Failed to update favorites: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DownloadSongAsync(Song song)
        {
            Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Starting download for song: '{song.Title}' (VideoId: {song.VideoId})");
            try
            {
                var existingDownload = await _downloadsService.GetDownloadBySongVideoIdAsync(song.VideoId);
                if (existingDownload != null)
                {
                    Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Song already downloaded");
                    ErrorMessage = "Song is already downloaded";
                    return;
                }

                var dbSong = await _songsService.GetOrCreateSongAsync(song);
                Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Song saved to database with ID: {dbSong.Id}");

                var downloadedSong = new DownloadedSong
                {
                    Id = Guid.NewGuid().ToString(),
                    SongId = dbSong.Id,
                    VideoId = song.VideoId,
                    Status = Enums.Enums.DownloadStatus.Pending,
                    CreatedAt = DateTime.Now,
                    CompletedAt = DateTime.MinValue
                };

                await _downloadsService.GetOrCreateDownloadAsync(downloadedSong);
                Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Download record created in database");

                Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Sending download request to Python worker...");
                var response = await _pythonWorker.DownloadAsync(song.VideoId);

                if (response.Success)
                {
                    Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Download completed successfully");
                }
                else
                {
                    Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Download failed: {response.Error}");
                    ErrorMessage = $"Download failed: {response.Error}";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] ERROR: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[SearchViewModel.DownloadSongAsync] Stack trace: {ex.StackTrace}");
                ErrorMessage = $"Failed to download song: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task AddSongToPlaylistAsync((Song Song, Playlist Playlist) parameter)
        {
            try
            {
                Debug.WriteLine($"[SearchViewModel.AddSongToPlaylistAsync] Adding '{parameter.Song.Title}' to playlist '{parameter.Playlist.Title}'");

                // Ensure song is in database
                var dbSong = await _songsService.GetOrCreateSongAsync(parameter.Song);

                // Check if song already in playlist
                var existingSongs = await _playlistsService.GetSongsFromPlaylistByPlaylistIdAsync(parameter.Playlist.Id);
                if (existingSongs.Any(ps => ps.SongId == dbSong.Id))
                {
                    ErrorMessage = $"ERROR:'{parameter.Song.Title}' is already in '{parameter.Playlist.Title}'";
                    return;
                }

                // Get max order index
                var maxOrderIndex = existingSongs.Any() ? existingSongs.Max(s => s.OrderIndex) : 0;

                var playlistSong = new PlaylistSong
                {
                    Id = Guid.NewGuid().ToString(),
                    PlaylistId = parameter.Playlist.Id,
                    SongId = dbSong.Id,
                    OrderIndex = maxOrderIndex + 1,
                    AddedAt = DateTime.UtcNow
                };

                await _playlistsService.AddSongToPlaylistAsync(playlistSong);
                Debug.WriteLine($"[SearchViewModel.AddSongToPlaylistAsync] Song added successfully");
                
                // Show success message
                ErrorMessage = $"SUCCESS:Added '{parameter.Song.Title}' to '{parameter.Playlist.Title}'";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.AddSongToPlaylistAsync] ERROR: {ex.Message}");
                ErrorMessage = $"ERROR:Failed to add song to playlist: {ex.Message}";
            }
        }

        private List<Song> ParseSearchResults(JsonElement data)
        {
            Debug.WriteLine($"[SearchViewModel.ParseSearchResults] Starting to parse search results");
            var songs = new List<Song>();

            try
            {
                JsonElement resultsElement;

                if (data.ValueKind == JsonValueKind.Array)
                {
                    resultsElement = data;
                }
                else if (data.TryGetProperty("results", out resultsElement))
                {
                    Debug.WriteLine($"[SearchViewModel.ParseSearchResults] Found 'results' property in object");
                }
                else
                {
                    Debug.WriteLine($"[SearchViewModel.ParseSearchResults] ERROR: Data is neither an array nor contains 'results' property");
                    return songs;
                }

                foreach (var item in resultsElement.EnumerateArray())
                {
                    try
                    {
                        var song = new Song
                        {
                            Id = item.TryGetProperty("videoId", out var id) && id.ValueKind == JsonValueKind.String
                                ? id.GetString() ?? string.Empty
                                : string.Empty,
                            VideoId = item.TryGetProperty("videoId", out var vid) && vid.ValueKind == JsonValueKind.String
                                ? vid.GetString() ?? string.Empty
                                : string.Empty,
                            Title = item.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String
                                ? title.GetString() ?? string.Empty
                                : string.Empty,
                            Duration = item.TryGetProperty("duration", out var duration) && duration.ValueKind == JsonValueKind.String
                                ? duration.GetString() ?? string.Empty
                                : string.Empty,
                            // Handle null year properly
                            Year = item.TryGetProperty("year", out var year) && year.ValueKind == JsonValueKind.Number
                                ? year.GetInt32()
                                : (int?)null,
                            // Handle null views properly  
                            Views = item.TryGetProperty("views", out var views) && views.ValueKind == JsonValueKind.String
                                ? ParseViews(views.GetString())
                                : (long?)null
                        };

                        // Parse artists array
                        if (item.TryGetProperty("artists", out var artists) && artists.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var artist in artists.EnumerateArray())
                            {
                                song.Artists.Add(new Enums.Artist
                                {
                                    // Handle null artist id
                                    Id = artist.TryGetProperty("id", out var aId) && aId.ValueKind == JsonValueKind.String
                                        ? aId.GetString() ?? string.Empty
                                        : string.Empty,
                                    Name = artist.TryGetProperty("name", out var aName) && aName.ValueKind == JsonValueKind.String
                                        ? aName.GetString() ?? string.Empty
                                        : string.Empty
                                });
                            }
                        }

                        // Parse album
                        if (item.TryGetProperty("album", out var album) && album.ValueKind == JsonValueKind.Object)
                        {
                            song.Album = new Enums.Album
                            {
                                Id = album.TryGetProperty("id", out var aId) && aId.ValueKind == JsonValueKind.String
                                    ? aId.GetString() ?? string.Empty
                                    : string.Empty,
                                Name = album.TryGetProperty("name", out var aName) && aName.ValueKind == JsonValueKind.String
                                    ? aName.GetString() ?? string.Empty
                                    : string.Empty
                            };
                        }

                        // Parse thumbnails
                        if (item.TryGetProperty("thumbnails", out var thumbnails) && thumbnails.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var thumb in thumbnails.EnumerateArray())
                            {
                                song.Thumbnails.Add(new Enums.Thumbnail
                                {
                                    Url = thumb.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String
                                        ? url.GetString() ?? string.Empty
                                        : string.Empty,
                                    Width = thumb.TryGetProperty("width", out var width) && width.ValueKind == JsonValueKind.Number
                                        ? width.GetInt32()
                                        : 0,
                                    Height = thumb.TryGetProperty("height", out var height) && height.ValueKind == JsonValueKind.Number
                                        ? height.GetInt32()
                                        : 0
                                });
                            }
                        }

                        if (!string.IsNullOrEmpty(song.VideoId))
                        {
                            songs.Add(song);
                        }
                    }
                    catch (Exception itemEx)
                    {
                        Debug.WriteLine($"[SearchViewModel.ParseSearchResults] Error parsing individual song: {itemEx.Message}");
                        // Continue to next song instead of failing completely
                        continue;
                    }
                }

                Debug.WriteLine($"[SearchViewModel.ParseSearchResults] Successfully parsed {songs.Count} songs");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SearchViewModel.ParseSearchResults] GENERAL PARSE ERROR: {ex.GetType().Name} - {ex.Message}");
                ErrorMessage = $"Failed to parse results: {ex.Message}";
            }

            return songs;
        }

        // Helper method to parse views string (e.g., "80M", "7.7M", "61K")
        private long? ParseViews(string? viewsStr)
        {
            if (string.IsNullOrWhiteSpace(viewsStr))
                return null;

            try
            {
                viewsStr = viewsStr.Trim().ToUpper();

                double multiplier = 1;
                if (viewsStr.EndsWith("K"))
                {
                    multiplier = 1_000;
                    viewsStr = viewsStr.TrimEnd('K');
                }
                else if (viewsStr.EndsWith("M"))
                {
                    multiplier = 1_000_000;
                    viewsStr = viewsStr.TrimEnd('M');
                }
                else if (viewsStr.EndsWith("B"))
                {
                    multiplier = 1_000_000_000;
                    viewsStr = viewsStr.TrimEnd('B');
                }

                if (double.TryParse(viewsStr, out var value))
                {
                    return (long)(value * multiplier);
                }
            }
            catch
            {
                // Ignore parsing errors
            }

            return null;
        }

        partial void OnSearchQueryChanged(string value)
        {
            Debug.WriteLine($"[SearchViewModel.OnSearchQueryChanged] Search query changed to: '{value}'");
            if (string.IsNullOrWhiteSpace(value))
            {
                Debug.WriteLine($"[SearchViewModel.OnSearchQueryChanged] Empty query, clearing {SearchResults.Count} results");
                SearchResults.Clear();
                HasResults = false;
            }
        }
    }
}
