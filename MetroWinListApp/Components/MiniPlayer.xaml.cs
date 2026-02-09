using MetroWinList.ViewModels;
using MetroWinList.Services.AppServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;

namespace MetroWinList.Components
{
    public sealed partial class MiniPlayer : UserControl
    {
        public MiniPlayerViewModel ViewModel { get; set; }
        private PlaybackService _playbackService;

        private bool _isSliderDragging = false;

        public MiniPlayer()
        {
            InitializeComponent();
            this.Loaded += MiniPlayer_Loaded;
        }

        private async void MiniPlayer_Loaded(object sender, RoutedEventArgs e)
        {
            // Initialize MPV player when component loads
            if (_playbackService != null)
            {
                System.Diagnostics.Debug.WriteLine("[MiniPlayer] Initializing PlaybackService with MPV player");
                await _playbackService.InitializeAsync();
                System.Diagnostics.Debug.WriteLine("[MiniPlayer] PlaybackService initialized successfully");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("[MiniPlayer] WARNING: Cannot initialize PlaybackService - service is null");
            }
        }

        public void Initialize(MiniPlayerViewModel viewModel, PlaybackService playbackService)
        {
            ViewModel = viewModel;
            _playbackService = playbackService;
            DataContext = ViewModel;

            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            
            UpdateUI();
        }

        private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                switch (e.PropertyName)
                {
                    case nameof(ViewModel.CurrentSongTitle):
                        SongTitleText.Text = ViewModel.CurrentSongTitle;
                        break;
                    case nameof(ViewModel.CurrentSongArtist):
                        ArtistText.Text = ViewModel.CurrentSongArtist;
                        break;
                    case nameof(ViewModel.CurrentSongThumbnail):
                        if (!string.IsNullOrEmpty(ViewModel.CurrentSongThumbnail))
                        {
                            AlbumArtImage.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(
                                new Uri(ViewModel.CurrentSongThumbnail));
                        }
                        break;
                    case nameof(ViewModel.IsPlaying):
                        PlayPauseIcon.Glyph = ViewModel.IsPlaying ? "\uE769" : "\uE768";
                        break;
                    case nameof(ViewModel.Position):
                        if (!_isSliderDragging)
                        {
                            CurrentTimeText.Text = ViewModel.PositionText;
                            if (ViewModel.Duration.TotalSeconds > 0)
                            {
                                ProgressSlider.Value = (ViewModel.Position.TotalSeconds / ViewModel.Duration.TotalSeconds) * 100;
                            }
                        }
                        break;
                    case nameof(ViewModel.Duration):
                        TotalTimeText.Text = ViewModel.DurationText;
                        break;
                    case nameof(ViewModel.Volume):
                        VolumeSlider.Value = ViewModel.Volume * 100;
                        UpdateVolumeIcon();
                        break;
                    case nameof(ViewModel.IsMuted):
                        UpdateVolumeIcon();
                        break;
                    case nameof(ViewModel.IsShuffle):
                        ShuffleButton.Opacity = ViewModel.IsShuffle ? 1.0 : 0.6;
                        break;
                    case nameof(ViewModel.RepeatMode):
                        UpdateRepeatIcon();
                        break;
                }
            });
        }

        private void UpdateUI()
        {
            if (ViewModel == null) return;

            SongTitleText.Text = ViewModel.CurrentSongTitle;
            ArtistText.Text = ViewModel.CurrentSongArtist;
            PlayPauseIcon.Glyph = ViewModel.IsPlaying ? "\uE769" : "\uE768";
            CurrentTimeText.Text = ViewModel.PositionText;
            TotalTimeText.Text = ViewModel.DurationText;
            VolumeSlider.Value = ViewModel.Volume * 100;
            ShuffleButton.Opacity = ViewModel.IsShuffle ? 1.0 : 0.6;
            UpdateVolumeIcon();
            UpdateRepeatIcon();
        }

        private void UpdateVolumeIcon()
        {
            if (ViewModel.IsMuted || ViewModel.Volume == 0)
            {
                VolumeIcon.Glyph = "\uE74F"; // Mute
            }
            else if (ViewModel.Volume < 0.33)
            {
                VolumeIcon.Glyph = "\uE993"; // Volume Low
            }
            else if (ViewModel.Volume < 0.66)
            {
                VolumeIcon.Glyph = "\uE994"; // Volume Medium
            }
            else
            {
                VolumeIcon.Glyph = "\uE767"; // Volume High
            }
        }

        private void UpdateRepeatIcon()
        {
            switch (ViewModel.RepeatMode)
            {
                case MetroWinListDb.Enums.Enums.RepeatMode.Off:
                    RepeatIcon.Glyph = "\uE8ED";
                    RepeatButton.Opacity = 0.6;
                    break;
                case MetroWinListDb.Enums.Enums.RepeatMode.All:
                    RepeatIcon.Glyph = "\uE8EE";
                    RepeatButton.Opacity = 1.0;
                    break;
                case MetroWinListDb.Enums.Enums.RepeatMode.One:
                    RepeatIcon.Glyph = "\uE8ED";
                    RepeatButton.Opacity = 1.0;
                    break;
            }
        }

        private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.PlayPauseCommand.Execute(null);
        }

        private void PreviousButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.PreviousCommand.Execute(null);
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.NextCommand.Execute(null);
        }

        private void ShuffleButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.ToggleShuffleCommand.Execute(null);
        }

        private void RepeatButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.ToggleRepeatCommand.Execute(null);
        }

        private void VolumeButton_Click(object sender, RoutedEventArgs e)
        {
            // Flyout will open automatically
        }

        private void VolumeSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.ChangeVolumeCommand.Execute(e.NewValue / 100.0);
            }
        }

        private void QueueButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.ToggleQueueCommand.Execute(null);
        }

        private void ProgressSlider_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            _isSliderDragging = true;
            ViewModel?.StartSliderDragCommand.Execute(null);
        }

        private void ProgressSlider_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            _isSliderDragging = false;
            if (ViewModel != null)
            {
                var position = (ProgressSlider.Value / 100.0) * ViewModel.Duration.TotalSeconds;
                ViewModel.EndSliderDragCommand.Execute(position);
            }
        }

        private void ProgressSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_isSliderDragging && ViewModel != null && ViewModel.Duration.TotalSeconds > 0)
            {
                var position = (e.NewValue / 100.0) * ViewModel.Duration.TotalSeconds;
                CurrentTimeText.Text = TimeSpan.FromSeconds(position).ToString(@"mm\:ss");
            }
        }
    }
}
