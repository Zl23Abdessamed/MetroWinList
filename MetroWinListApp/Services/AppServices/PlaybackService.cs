using MetroWinListDb.Models;
using MetroWinList.Services.DbServices;
using Microsoft.UI.Dispatching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.Services.AppServices
{
    public class PlaybackService : IDisposable
    {
        private readonly IDbPlayHistoryService _playHistoryService;
        private readonly IDbPlaybackQueueService _queueService;
        private readonly IDbDownloadsService _downloadsService;
        private readonly IDbSongsService _songsService;
        private readonly PythonWorkerService _pythonWorker;
        private readonly DispatcherQueue _dispatcherQueue;

        private MpvPlayerService? _mpvPlayer;
        private bool _isInitialized = false;

        private List<Song> _currentQueue = [];
        private int _currentIndex = -1;
        private bool _isShuffle = false;
        private RepeatMode _repeatMode = RepeatMode.Off;
        private List<int> _shuffleIndices = [];
        private int _shufflePosition = -1;
        
        private double _volume = 1.0;
        private bool _isMuted = false;
        private TimeSpan _position = TimeSpan.Zero;
        private TimeSpan _duration = TimeSpan.Zero;

        public Song? CurrentSong => _currentIndex >= 0 && _currentIndex < _currentQueue.Count 
            ? _currentQueue[_currentIndex] 
            : null;

        public bool IsPlaying { get; private set; }
        public bool IsShuffle 
        { 
            get => _isShuffle;
            set
            {
                if (_isShuffle != value)
                {
                    _isShuffle = value;
                    if (_isShuffle)
                    {
                        GenerateShuffleOrder();
                    }
                    ShuffleChanged?.Invoke(this, _isShuffle);
                }
            }
        }

        public RepeatMode RepeatMode
        {
            get => _repeatMode;
            set
            {
                if (_repeatMode != value)
                {
                    _repeatMode = value;
                    RepeatModeChanged?.Invoke(this, _repeatMode);
                }
            }
        }

        public double Volume
        {
            get => _volume;
            set
            {
                _volume = Math.Clamp(value, 0.0, 1.0);
                _ = _mpvPlayer?.SetVolumeAsync(_volume * 100); // mpv uses 0-100 scale
                VolumeChanged?.Invoke(this, _volume);
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            set
            {
                _isMuted = value;
                _ = _mpvPlayer?.SetMuteAsync(value);
                MuteChanged?.Invoke(this, value);
            }
        }

        public TimeSpan Position
        {
            get => _position;
            set
            {
                _ = _mpvPlayer?.SeekAsync(value.TotalSeconds);
            }
        }

        public TimeSpan Duration => _duration;

        public List<Song> CurrentQueue => new List<Song>(_currentQueue);

        public event EventHandler<Song>? SongChanged;
        public event EventHandler<bool>? PlaybackStateChanged;
        public event EventHandler<TimeSpan>? PositionChanged;
        public event EventHandler? QueueChanged;
        public event EventHandler<bool>? ShuffleChanged;
        public event EventHandler<RepeatMode>? RepeatModeChanged;
        public event EventHandler<double>? VolumeChanged;
        public event EventHandler<bool>? MuteChanged;
        public event EventHandler<string>? ErrorOccurred;

        public PlaybackService(
            IDbPlayHistoryService playHistoryService,
            IDbPlaybackQueueService queueService,
            IDbDownloadsService downloadsService,
            IDbSongsService songsService,
            PythonWorkerService pythonWorker,
            DispatcherQueue dispatcherQueue)
        {
            _playHistoryService = playHistoryService;
            _queueService = queueService;
            _downloadsService = downloadsService;
            _songsService = songsService;
            _pythonWorker = pythonWorker;
            _dispatcherQueue = dispatcherQueue;
        }

        /// <summary>
        /// Initialize the MPV player. Call this after UI is loaded.
        /// </summary>
        public async Task InitializeAsync()
        {
            if (_isInitialized) return;
            
            _mpvPlayer = new MpvPlayerService(_dispatcherQueue);
            
            // Subscribe to MPV events
            _mpvPlayer.PlaybackStateChanged += OnMpvPlaybackStateChanged;
            _mpvPlayer.PositionChanged += OnMpvPositionChanged;
            _mpvPlayer.DurationChanged += OnMpvDurationChanged;
            _mpvPlayer.MediaEnded += OnMpvMediaEnded;
            _mpvPlayer.ErrorOccurred += OnMpvErrorOccurred;
            _mpvPlayer.MediaLoaded += OnMpvMediaLoaded;
            
            var initialized = await _mpvPlayer.InitializeAsync();
            if (!initialized)
            {
                System.Diagnostics.Debug.WriteLine("[PlaybackService] ERROR: Failed to initialize MPV player");
                ErrorOccurred?.Invoke(this, "Failed to initialize MPV player. Make sure mpv.exe exists in Scripts/mpv/");
            }
            else
            {
                _isInitialized = true;
                System.Diagnostics.Debug.WriteLine("[PlaybackService] MPV player initialized successfully");
                
                // Set initial volume
                await _mpvPlayer.SetVolumeAsync(_volume * 100);
            }
        }

        private void OnMpvPlaybackStateChanged(object? sender, bool isPlaying)
        {
            IsPlaying = isPlaying;
            PlaybackStateChanged?.Invoke(this, isPlaying);
        }

        private void OnMpvPositionChanged(object? sender, double positionSeconds)
        {
            _position = TimeSpan.FromSeconds(positionSeconds);
            PositionChanged?.Invoke(this, _position);
        }

        private void OnMpvDurationChanged(object? sender, double durationSeconds)
        {
            _duration = TimeSpan.FromSeconds(durationSeconds);
        }

        private async void OnMpvMediaEnded(object? sender, EventArgs e)
        {
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(this, false);

            if (_repeatMode == RepeatMode.One)
            {
                // Replay current song
                if (CurrentSong != null)
                {
                    await LoadAndPlaySongAsync(CurrentSong);
                }
            }
            else
            {
                await NextAsync();
            }
        }

        private void OnMpvErrorOccurred(object? sender, string error)
        {
            System.Diagnostics.Debug.WriteLine($"[PlaybackService] MPV Error: {error}");
            ErrorOccurred?.Invoke(this, error);
        }

        private async void OnMpvMediaLoaded(object? sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("[PlaybackService] MPV Media loaded successfully");
            if (CurrentSong != null)
            {
                await TrackSongPlayAsync(CurrentSong);
            }
        }

        public async Task PlaySongAsync(Song song, bool addToQueue = true)
        {
            System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlaySongAsync] Starting playback for: '{song.Title}' (VideoId: {song.VideoId})");
            
            if (addToQueue)
            {
                _currentQueue.Clear();
                _currentQueue.Add(song);
                _currentIndex = 0;
                if (_isShuffle)
                {
                    GenerateShuffleOrder();
                }
                QueueChanged?.Invoke(this, EventArgs.Empty);
            }

            await LoadAndPlaySongAsync(song);
            System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlaySongAsync] Completed playback start for: '{song.Title}'");
        }

        public async Task PlaySongsAsync(List<Song> songs, int startIndex = 0)
        {
            if (songs == null || songs.Count == 0)
                return;

            _currentQueue = new List<Song>(songs);
            _currentIndex = Math.Clamp(startIndex, 0, _currentQueue.Count - 1);

            if (_isShuffle)
            {
                GenerateShuffleOrder();
            }

            QueueChanged?.Invoke(this, EventArgs.Empty);

            await LoadAndPlaySongAsync(_currentQueue[_currentIndex]);
        }

        /// <summary>
        /// Play a song from a direct stream URL (bypassing yt-dlp extraction)
        /// </summary>
        public async Task PlayFromStreamUrlAsync(Song song, string streamUrl, Dictionary<string, string>? httpHeaders = null)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlayFromStreamUrlAsync] Playing '{song.Title}' from direct URL");
                
                if (_mpvPlayer == null || !_isInitialized)
                {
                    System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlayFromStreamUrlAsync] ERROR: MPV Player not initialized!");
                    await InitializeAsync();
                    if (!_isInitialized)
                    {
                        ErrorOccurred?.Invoke(this, "MPV Player not initialized. Please restart the app.");
                        return;
                    }
                }

                // Update queue
                _currentQueue.Clear();
                _currentQueue.Add(song);
                _currentIndex = 0;
                if (_isShuffle)
                {
                    GenerateShuffleOrder();
                }
                QueueChanged?.Invoke(this, EventArgs.Empty);

                // Play the direct URL with headers if provided
                if (httpHeaders != null && httpHeaders.Count > 0)
                {
                    await _mpvPlayer.PlayUrlWithHeadersAsync(streamUrl, httpHeaders);
                }
                else
                {
                    await _mpvPlayer.PlayUrlAsync(streamUrl);
                }
                
                SongChanged?.Invoke(this, song);
                
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlayFromStreamUrlAsync] Started playback from stream URL");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.PlayFromStreamUrlAsync] ERROR: {ex.Message}");
                ErrorOccurred?.Invoke(this, $"Failed to play from stream URL: {ex.Message}");
            }
        }

        private async Task LoadAndPlaySongAsync(Song song)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Loading song: '{song.Title}'");
                
                if (_mpvPlayer == null || !_isInitialized)
                {
                    System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] ERROR: MPV Player not initialized!");
                    await InitializeAsync();
                    if (!_isInitialized)
                    {
                        ErrorOccurred?.Invoke(this, "MPV Player not initialized. Please restart the app.");
                        return;
                    }
                }
                
                // Try to check for downloaded version first
                try
                {
                    var downloadedSong = await _downloadsService.GetDownloadBySongVideoIdAsync(song.VideoId);

                    if (downloadedSong != null && downloadedSong.Status == DownloadStatus.Completed)
                    {
                        var localPath = GetLocalFilePath(song.VideoId);
                        if (System.IO.File.Exists(localPath))
                        {
                            System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Playing from local file: {localPath}");
                            await _mpvPlayer.PlayUrlAsync(localPath);
                            SongChanged?.Invoke(this, song);
                            return;
                        }
                    }
                }
                catch (Exception dbEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[PlaybackService] Database check failed: {dbEx.Message}, falling back to streaming");
                }

                // Use Python worker to extract stream URL with HTTP headers
                // This is more reliable than MPV's built-in yt-dlp hook
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Extracting stream URL via Python worker: VideoId={song.VideoId}");
                var response = await _pythonWorker.GetStreamUrlAsync(song.VideoId);

                if (response?.Success == true && response.Data.HasValue)
                {
                    var data = response.Data.Value;
                    if (data.TryGetProperty("stream_url", out var streamUrlElement))
                    {
                        var streamUrl = streamUrlElement.GetString();
                        if (!string.IsNullOrEmpty(streamUrl))
                        {
                            // Extract HTTP headers
                            Dictionary<string, string>? headers = null;
                            if (data.TryGetProperty("http_headers", out var headersElement))
                            {
                                headers = new Dictionary<string, string>();
                                foreach (var prop in headersElement.EnumerateObject())
                                {
                                    var val = prop.Value.GetString();
                                    if (!string.IsNullOrEmpty(val))
                                        headers[prop.Name] = val;
                                }
                            }

                            System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Got stream URL, playing with {headers?.Count ?? 0} headers");
                            
                            if (headers != null && headers.Count > 0)
                            {
                                await _mpvPlayer.PlayUrlWithHeadersAsync(streamUrl, headers);
                            }
                            else
                            {
                                await _mpvPlayer.PlayUrlAsync(streamUrl);
                            }
                            
                            SongChanged?.Invoke(this, song);
                            return;
                        }
                    }
                }

                System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Python worker extraction failed, error: {response?.Error ?? "unknown"}");
                ErrorOccurred?.Invoke(this, $"Failed to get stream URL: {response?.Error ?? "Unknown error"}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] EXCEPTION: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.LoadAndPlaySongAsync] Stack trace: {ex.StackTrace}");
                ErrorOccurred?.Invoke(this, $"Failed to load song: {ex.Message}");
            }
        }

        private async Task<string?> GetStreamUrlAsync(string videoId)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Requesting stream URL for: {videoId}");
                var response = await _pythonWorker.GetStreamUrlAsync(videoId);
                if (response?.Success == true && response.Data.HasValue)
                {
                    var data = response.Data.Value;
                    if (data.TryGetProperty("stream_url", out var streamUrlElement))
                    {
                        var streamUrl = streamUrlElement.GetString();
                        
                        // Log format information
                        if (data.TryGetProperty("ext", out var extElement))
                        {
                            System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Format extension: {extElement.GetString()}");
                        }
                        if (data.TryGetProperty("acodec", out var acodecElement))
                        {
                            System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Audio codec: {acodecElement.GetString()}");
                        }
                        if (data.TryGetProperty("format_id", out var formatIdElement))
                        {
                            System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Format ID: {formatIdElement.GetString()}");
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Got stream URL: {streamUrl?.Substring(0, Math.Min(100, streamUrl?.Length ?? 0))}...");
                        return streamUrl;
                    }
                }
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] Failed to get stream URL. Response success: {response?.Success}");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PlaybackService.GetStreamUrlAsync] ERROR: {ex.Message}");
                return null;
            }
        }

        private string GetLocalFilePath(string videoId)
        {
            var downloadsPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, 
                "Scripts", 
                "python", 
                "downloads", 
                $"{videoId}.mp3");
            return downloadsPath;
        }

        public void Play()
        {
            _ = _mpvPlayer?.PlayAsync();
        }

        public void Pause()
        {
            _ = _mpvPlayer?.PauseAsync();
        }

        public void TogglePlayPause()
        {
            _ = _mpvPlayer?.TogglePlayPauseAsync();
        }

        public async Task NextAsync()
        {
            if (_currentQueue.Count == 0)
                return;

            if (_isShuffle)
            {
                _shufflePosition++;
                if (_shufflePosition >= _shuffleIndices.Count)
                {
                    if (_repeatMode == RepeatMode.All)
                    {
                        _shufflePosition = 0;
                    }
                    else
                    {
                        Stop();
                        return;
                    }
                }
                _currentIndex = _shuffleIndices[_shufflePosition];
            }
            else
            {
                _currentIndex++;
                if (_currentIndex >= _currentQueue.Count)
                {
                    if (_repeatMode == RepeatMode.All)
                    {
                        _currentIndex = 0;
                    }
                    else
                    {
                        Stop();
                        return;
                    }
                }
            }

            await LoadAndPlaySongAsync(_currentQueue[_currentIndex]);
        }

        public async Task PreviousAsync()
        {
            if (_currentQueue.Count == 0)
                return;

            if (Position.TotalSeconds > 3)
            {
                Position = TimeSpan.Zero;
                return;
            }

            if (_isShuffle)
            {
                _shufflePosition--;
                if (_shufflePosition < 0)
                {
                    if (_repeatMode == RepeatMode.All)
                    {
                        _shufflePosition = _shuffleIndices.Count - 1;
                    }
                    else
                    {
                        _shufflePosition = 0;
                        return;
                    }
                }
                _currentIndex = _shuffleIndices[_shufflePosition];
            }
            else
            {
                _currentIndex--;
                if (_currentIndex < 0)
                {
                    if (_repeatMode == RepeatMode.All)
                    {
                        _currentIndex = _currentQueue.Count - 1;
                    }
                    else
                    {
                        _currentIndex = 0;
                        return;
                    }
                }
            }

            await LoadAndPlaySongAsync(_currentQueue[_currentIndex]);
        }

        public void Stop()
        {
            _ = _mpvPlayer?.StopAsync();
            _position = TimeSpan.Zero;
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(this, false);
        }

        public void Seek(TimeSpan position)
        {
            _ = _mpvPlayer?.SeekAsync(position.TotalSeconds);
            PositionChanged?.Invoke(this, position);
        }

        public void ToggleShuffle()
        {
            IsShuffle = !IsShuffle;
        }

        public void ToggleRepeat()
        {
            RepeatMode = _repeatMode switch
            {
                RepeatMode.Off => RepeatMode.All,
                RepeatMode.All => RepeatMode.One,
                RepeatMode.One => RepeatMode.Off,
                _ => RepeatMode.Off
            };
        }

        public void AddToQueue(Song song)
        {
            _currentQueue.Add(song);
            if (_isShuffle)
            {
                GenerateShuffleOrder();
            }
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        public void AddToQueue(List<Song> songs)
        {
            _currentQueue.AddRange(songs);
            if (_isShuffle)
            {
                GenerateShuffleOrder();
            }
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        public void RemoveFromQueue(int index)
        {
            if (index >= 0 && index < _currentQueue.Count)
            {
                _currentQueue.RemoveAt(index);
                
                if (_currentIndex > index)
                {
                    _currentIndex--;
                }
                else if (_currentIndex == index)
                {
                    _ = NextAsync();
                }

                if (_isShuffle)
                {
                    GenerateShuffleOrder();
                }

                QueueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void ClearQueue()
        {
            Stop();
            _currentQueue.Clear();
            _currentIndex = -1;
            _shuffleIndices.Clear();
            _shufflePosition = -1;
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void GenerateShuffleOrder()
        {
            if (_currentQueue.Count == 0)
            {
                _shuffleIndices.Clear();
                _shufflePosition = -1;
                return;
            }

            _shuffleIndices = Enumerable.Range(0, _currentQueue.Count).ToList();
            
            var currentSongIndex = _currentIndex;
            if (currentSongIndex >= 0 && currentSongIndex < _shuffleIndices.Count)
            {
                _shuffleIndices.RemoveAt(currentSongIndex);
            }

            var random = new Random();
            for (int i = _shuffleIndices.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (_shuffleIndices[j], _shuffleIndices[i]) = (_shuffleIndices[i], _shuffleIndices[j]);
            }

            if (currentSongIndex >= 0)
            {
                _shuffleIndices.Insert(0, currentSongIndex);
            }

            _shufflePosition = 0;
        }

        public async Task SaveQueueStateAsync()
        {
            try
            {
                await _queueService.ClearQueueAsync();

                for (int i = 0; i < _currentQueue.Count; i++)
                {
                    var queueItem = new PlaybackQueueItem
                    {
                        Id = Guid.NewGuid().ToString(),
                        SongId = _currentQueue[i].Id,
                        OrderIndex = i,
                        IsCurrent = i == _currentIndex,
                        AddedAt = DateTime.UtcNow
                    };

                    await _queueService.GetOrCreateQueueItemAsync(queueItem);
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Failed to save queue state: {ex.Message}");
            }
        }

        public async Task RestoreQueueStateAsync()
        {
            try
            {
                var queueItems = await _queueService.GetAllQueueItemsAsync();
                if (queueItems.Count == 0)
                    return;

                _currentQueue.Clear();
                var currentItemIndex = -1;

                foreach (var item in queueItems)
                {
                    var song = await _songsService.GetSongByIdAsync(item.SongId);
                    if (song != null)
                    {
                        _currentQueue.Add(song);
                        if (item.IsCurrent)
                        {
                            currentItemIndex = _currentQueue.Count - 1;
                        }
                    }
                }

                if (_currentQueue.Count > 0)
                {
                    _currentIndex = Math.Max(0, currentItemIndex);
                    QueueChanged?.Invoke(this, EventArgs.Empty);
                    
                    await LoadAndPlaySongAsync(_currentQueue[_currentIndex]);
                    Pause();
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Failed to restore queue state: {ex.Message}");
            }
        }

        private async Task TrackSongPlayAsync(Song song)
        {
            try
            {
                // Try to save song to database first (if not already there)
                try
                {
                    await _songsService.GetOrCreateSongAsync(song);
                }
                catch (Exception songEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[PlaybackService] Failed to save song to database: {songEx.Message}");
                    // Continue even if database save fails
                }

                var existingHistory = await _playHistoryService.GetPlayHistoryBySongIdAsync(song.Id);

                if (existingHistory != null)
                {
                    existingHistory.ListeningTimes++;
                    existingHistory.LastPlayedAt = DateTime.UtcNow;
                    await _playHistoryService.UpdatePlayHistoryAsync(existingHistory);
                }
                else
                {
                    var newHistory = new PlayHistory
                    {
                        Id = Guid.NewGuid().ToString(),
                        SongId = song.Id,
                        VideoId = song.VideoId,
                        ListeningTimes = 1,
                        FirstPlayedAt = DateTime.UtcNow,
                        LastPlayedAt = DateTime.UtcNow
                    };

                    await _playHistoryService.GetOrCreatePlayHistoryAsync(newHistory);
                }
            }
            catch (Exception ex)
            {
                // Don't fail playback if tracking fails
                System.Diagnostics.Debug.WriteLine($"[PlaybackService] Failed to track song play: {ex.Message}");
            }
        }

        public void VolumeUp(double increment = 0.1)
        {
            Volume = Math.Min(1.0, Volume + increment);
        }

        public void VolumeDown(double decrement = 0.1)
        {
            Volume = Math.Max(0.0, Volume - decrement);
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
        }

        public void Dispose()
        {
            if (_mpvPlayer != null)
            {
                _mpvPlayer.PlaybackStateChanged -= OnMpvPlaybackStateChanged;
                _mpvPlayer.PositionChanged -= OnMpvPositionChanged;
                _mpvPlayer.DurationChanged -= OnMpvDurationChanged;
                _mpvPlayer.MediaEnded -= OnMpvMediaEnded;
                _mpvPlayer.ErrorOccurred -= OnMpvErrorOccurred;
                _mpvPlayer.MediaLoaded -= OnMpvMediaLoaded;
                _mpvPlayer.Dispose();
            }
        }
    }
}
