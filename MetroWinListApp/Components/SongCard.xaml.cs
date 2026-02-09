using MetroWinListDb.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetroWinList.Components
{
    public sealed partial class SongCard : UserControl
    {
        public static readonly DependencyProperty SongProperty =
            DependencyProperty.Register(nameof(Song), typeof(Song), typeof(SongCard), 
                new PropertyMetadata(null, OnSongChanged));

        public static readonly DependencyProperty PlaylistsProperty =
            DependencyProperty.Register(nameof(Playlists), typeof(IEnumerable<Playlist>), typeof(SongCard),
                new PropertyMetadata(null, OnPlaylistsChanged));

        public Song? Song
        {
            get => (Song?)GetValue(SongProperty);
            set => SetValue(SongProperty, value);
        }

        public IEnumerable<Playlist>? Playlists
        {
            get => (IEnumerable<Playlist>?)GetValue(PlaylistsProperty);
            set => SetValue(PlaylistsProperty, value);
        }

        public event EventHandler<Song>? PlayRequested;
        public event EventHandler<Song>? AddToFavoritesRequested;
        public event EventHandler<Song>? DownloadRequested;
        public event EventHandler<(Song Song, Playlist Playlist)>? AddToPlaylistRequested;

        public SongCard()
        {
            this.InitializeComponent();
        }

        private static void OnSongChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongCard card && e.NewValue is Song song)
            {
                card.UpdateUI(song);
            }
        }

        private static void OnPlaylistsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongCard card)
            {
                card.UpdatePlaylistsMenu();
            }
        }

        private void UpdateUI(Song song)
        {
            TitleText.Text = song.Title ?? "Unknown";
            ArtistText.Text = song.Artists?.FirstOrDefault()?.Name ?? "Unknown Artist";
            DurationText.Text = song.Duration ?? "0:00";

            var thumbnail = song.Thumbnails?.OrderByDescending(t => t.Width).FirstOrDefault();
            if (thumbnail != null && !string.IsNullOrEmpty(thumbnail.Url))
            {
                ThumbnailImage.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(
                    new Uri(thumbnail.Url));
            }
        }

        private void UpdatePlaylistsMenu()
        {
            // Debug output
            System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] Called. Playlists is null: {Playlists == null}");
            if (Playlists != null)
            {
                var count = Playlists.Count();
                System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] Playlists count: {count}");
                foreach (var pl in Playlists)
                {
                    System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] Playlist: {pl.Title}");
                }
            }

            // Find the submenu by name
            var playlistSubItem = OptionsMenu?.Items
                .OfType<MenuFlyoutSubItem>()
                .FirstOrDefault(item => item.Name == "AddToPlaylistSubItem");
                
            System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] playlistSubItem found: {playlistSubItem != null}");
                
            if (playlistSubItem != null)
            {
                playlistSubItem.Items.Clear();

                if (Playlists != null && Playlists.Any())
                {
                    foreach (var playlist in Playlists)
                    {
                        var menuItem = new MenuFlyoutItem
                        {
                            Text = playlist.Title,
                            Tag = playlist
                        };
                        menuItem.Click += PlaylistMenuItem_Click;
                        playlistSubItem.Items.Add(menuItem);
                        System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] Added playlist menu item: {playlist.Title}");
                    }
                }
                else
                {
                    var emptyItem = new MenuFlyoutItem
                    {
                        Text = "No playlists available",
                        IsEnabled = false
                    };
                    playlistSubItem.Items.Add(emptyItem);
                    System.Diagnostics.Debug.WriteLine($"[SongCard.UpdatePlaylistsMenu] Added 'No playlists available' item");
                }
            }
        }

        private void OptionsMenu_Opening(object sender, object e)
        {
            // Update the playlists menu every time the menu opens
            // to ensure it has the latest playlists
            UpdatePlaylistsMenu();
        }

        private void Card_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            // Fade in the hover overlay
            var storyboard = new Storyboard();
            var fadeIn = new DoubleAnimation
            {
                To = 1,
                Duration = new Duration(TimeSpan.FromMilliseconds(200)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(fadeIn, HoverOverlay);
            Storyboard.SetTargetProperty(fadeIn, "Opacity");
            storyboard.Children.Add(fadeIn);
            storyboard.Begin();
        }

        private void Card_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            // Fade out the hover overlay
            var storyboard = new Storyboard();
            var fadeOut = new DoubleAnimation
            {
                To = 0,
                Duration = new Duration(TimeSpan.FromMilliseconds(200)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            Storyboard.SetTarget(fadeOut, HoverOverlay);
            Storyboard.SetTargetProperty(fadeOut, "Opacity");
            storyboard.Children.Add(fadeOut);
            storyboard.Begin();
        }

        private void PlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (Song != null)
            {
                PlayRequested?.Invoke(this, Song);
            }
        }

        private void PlayMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (Song != null)
            {
                PlayRequested?.Invoke(this, Song);
            }
        }

        private void AddToFavoritesMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (Song != null)
            {
                AddToFavoritesRequested?.Invoke(this, Song);
            }
        }

        private void DownloadMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (Song != null)
            {
                DownloadRequested?.Invoke(this, Song);
            }
        }

        private void PlaylistMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem menuItem && menuItem.Tag is Playlist playlist && Song != null)
            {
                AddToPlaylistRequested?.Invoke(this, (Song, playlist));
            }
        }
    }
}
