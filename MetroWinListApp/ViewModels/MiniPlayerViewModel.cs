using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.ViewModels
{
    public partial class MiniPlayerViewModel : ObservableObject
    {
        private readonly PlaybackService _playbackService;

        [ObservableProperty]
        private Song? _currentSong;

        [ObservableProperty]
        private bool _isPlaying;

        [ObservableProperty]
        private bool _isShuffle;

        [ObservableProperty]
        private RepeatMode _repeatMode = RepeatMode.Off;

        [ObservableProperty]
        private double _volume = 1.0;

        [ObservableProperty]
        private bool _isMuted;

        [ObservableProperty]
        private TimeSpan _position = TimeSpan.Zero;

        [ObservableProperty]
        private TimeSpan _duration = TimeSpan.Zero;

        [ObservableProperty]
        private double _sliderPosition;

        [ObservableProperty]
        private bool _isSliderDragging;

        [ObservableProperty]
        private ObservableCollection<Song> _queue = [];

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private bool _showQueue;

        public string CurrentSongTitle => CurrentSong?.Title ?? "No song playing";
        
        public string CurrentSongArtist => CurrentSong?.Artists?.FirstOrDefault()?.Name ?? "Unknown Artist";
        
        public string CurrentSongThumbnail => CurrentSong?.Thumbnails?.OrderByDescending(t => t.Width).FirstOrDefault()?.Url ?? string.Empty;

        public string PositionText => $"{Position:mm\\:ss}";
        
        public string DurationText => $"{Duration:mm\\:ss}";

        public string RepeatModeIcon => RepeatMode switch
        {
            RepeatMode.Off => "\uE8ED", // RepeatOff icon
            RepeatMode.All => "\uE8EE", // RepeatAll icon
            RepeatMode.One => "\uE8ED", // RepeatOne icon
            _ => "\uE8ED"
        };

        public string PlayPauseIcon => IsPlaying ? "\uE769" : "\uE768"; // Pause : Play

        public MiniPlayerViewModel(PlaybackService playbackService)
        {
            _playbackService = playbackService;

            _playbackService.SongChanged += OnSongChanged;
            _playbackService.PlaybackStateChanged += OnPlaybackStateChanged;
            _playbackService.PositionChanged += OnPositionChanged;
            _playbackService.QueueChanged += OnQueueChanged;
            _playbackService.ShuffleChanged += OnShuffleChanged;
            _playbackService.RepeatModeChanged += OnRepeatModeChanged;
            _playbackService.VolumeChanged += OnVolumeChanged;
            _playbackService.MuteChanged += OnMuteChanged;
            _playbackService.ErrorOccurred += OnErrorOccurred;

            Volume = _playbackService.Volume;
            IsMuted = _playbackService.IsMuted;
            IsShuffle = _playbackService.IsShuffle;
            RepeatMode = _playbackService.RepeatMode;
        }

        [RelayCommand]
        private void PlayPause()
        {
            _playbackService.TogglePlayPause();
        }

        [RelayCommand]
        private async Task NextAsync()
        {
            await _playbackService.NextAsync();
        }

        [RelayCommand]
        private async Task PreviousAsync()
        {
            await _playbackService.PreviousAsync();
        }

        [RelayCommand]
        private void ToggleShuffle()
        {
            _playbackService.ToggleShuffle();
        }

        [RelayCommand]
        private void ToggleRepeat()
        {
            _playbackService.ToggleRepeat();
        }

        [RelayCommand]
        private void ToggleMute()
        {
            _playbackService.ToggleMute();
        }

        [RelayCommand]
        private void VolumeUp()
        {
            _playbackService.VolumeUp();
        }

        [RelayCommand]
        private void VolumeDown()
        {
            _playbackService.VolumeDown();
        }

        [RelayCommand]
        private void ChangeVolume(double volume)
        {
            _playbackService.Volume = volume;
        }

        [RelayCommand]
        private void SeekTo(double position)
        {
            if (Duration.TotalSeconds > 0)
            {
                var newPosition = TimeSpan.FromSeconds(position);
                _playbackService.Seek(newPosition);
            }
        }

        [RelayCommand]
        private void StartSliderDrag()
        {
            IsSliderDragging = true;
        }

        [RelayCommand]
        private void EndSliderDrag(double position)
        {
            IsSliderDragging = false;
            SeekTo(position);
        }

        [RelayCommand]
        private void ToggleQueue()
        {
            ShowQueue = !ShowQueue;
        }

        [RelayCommand]
        private async Task PlayFromQueueAsync(Song song)
        {
            try
            {
                var index = Queue.IndexOf(song);
                if (index >= 0)
                {
                    await _playbackService.PlaySongsAsync(Queue.ToList(), index);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play from queue: {ex.Message}";
            }
        }

        [RelayCommand]
        private void RemoveFromQueue(Song song)
        {
            var index = Queue.IndexOf(song);
            if (index >= 0)
            {
                _playbackService.RemoveFromQueue(index);
            }
        }

        [RelayCommand]
        private void ClearQueue()
        {
            _playbackService.ClearQueue();
        }

        [RelayCommand]
        private void SkipForward()
        {
            var newPosition = Position.Add(TimeSpan.FromSeconds(10));
            if (newPosition <= Duration)
            {
                _playbackService.Seek(newPosition);
            }
        }

        [RelayCommand]
        private void SkipBackward()
        {
            var newPosition = Position.Subtract(TimeSpan.FromSeconds(10));
            if (newPosition >= TimeSpan.Zero)
            {
                _playbackService.Seek(newPosition);
            }
            else
            {
                _playbackService.Seek(TimeSpan.Zero);
            }
        }

        private void OnSongChanged(object? sender, Song song)
        {
            CurrentSong = song;
            Duration = _playbackService.Duration;
            
            OnPropertyChanged(nameof(CurrentSongTitle));
            OnPropertyChanged(nameof(CurrentSongArtist));
            OnPropertyChanged(nameof(CurrentSongThumbnail));
        }

        private void OnPlaybackStateChanged(object? sender, bool isPlaying)
        {
            IsPlaying = isPlaying;
            OnPropertyChanged(nameof(PlayPauseIcon));
        }

        private void OnPositionChanged(object? sender, TimeSpan position)
        {
            if (!IsSliderDragging)
            {
                Position = position;
                
                if (Duration.TotalSeconds > 0)
                {
                    SliderPosition = position.TotalSeconds;
                }
                
                OnPropertyChanged(nameof(PositionText));
            }

            if (_playbackService.Duration != Duration)
            {
                Duration = _playbackService.Duration;
                OnPropertyChanged(nameof(DurationText));
            }
        }

        private void OnQueueChanged(object? sender, EventArgs e)
        {
            Queue.Clear();
            foreach (var song in _playbackService.CurrentQueue)
            {
                Queue.Add(song);
            }
        }

        private void OnShuffleChanged(object? sender, bool isShuffle)
        {
            IsShuffle = isShuffle;
        }

        private void OnRepeatModeChanged(object? sender, RepeatMode repeatMode)
        {
            RepeatMode = repeatMode;
            OnPropertyChanged(nameof(RepeatModeIcon));
        }

        private void OnVolumeChanged(object? sender, double volume)
        {
            Volume = volume;
        }

        private void OnMuteChanged(object? sender, bool isMuted)
        {
            IsMuted = isMuted;
        }

        private void OnErrorOccurred(object? sender, string error)
        {
            ErrorMessage = error;
        }

        public void HandleKeyboardShortcut(string shortcut)
        {
            switch (shortcut.ToLower())
            {
                case "space":
                case "playpause":
                    PlayPause();
                    break;
                case "next":
                case "ctrl+right":
                    _ = NextAsync();
                    break;
                case "previous":
                case "ctrl+left":
                    _ = PreviousAsync();
                    break;
                case "volumeup":
                case "ctrl+up":
                    VolumeUp();
                    break;
                case "volumedown":
                case "ctrl+down":
                    VolumeDown();
                    break;
                case "mute":
                case "ctrl+m":
                    ToggleMute();
                    break;
                case "shuffle":
                case "ctrl+shift+s":
                    ToggleShuffle();
                    break;
                case "repeat":
                case "ctrl+shift+r":
                    ToggleRepeat();
                    break;
                default:
                    break;
            }
        }

        public async Task SaveStateAsync()
        {
            await _playbackService.SaveQueueStateAsync();
        }

        public async Task RestoreStateAsync()
        {
            await _playbackService.RestoreQueueStateAsync();
        }
    }
}
