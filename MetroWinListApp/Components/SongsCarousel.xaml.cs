using MetroWinListDb.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.ObjectModel;

namespace MetroWinList.Components
{
    public sealed partial class SongsCarousel : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(SongsCarousel), 
                new PropertyMetadata("Songs", OnTitleChanged));

        public static readonly DependencyProperty SongsProperty =
            DependencyProperty.Register(nameof(Songs), typeof(ObservableCollection<Song>), typeof(SongsCarousel), 
                new PropertyMetadata(null));

        public static readonly DependencyProperty ShowViewAllProperty =
            DependencyProperty.Register(nameof(ShowViewAll), typeof(bool), typeof(SongsCarousel), 
                new PropertyMetadata(true, OnShowViewAllChanged));

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public ObservableCollection<Song> Songs
        {
            get => (ObservableCollection<Song>)GetValue(SongsProperty);
            set => SetValue(SongsProperty, value);
        }

        public bool ShowViewAll
        {
            get => (bool)GetValue(ShowViewAllProperty);
            set => SetValue(ShowViewAllProperty, value);
        }

        public event EventHandler<Song>? PlayRequested;
        public event EventHandler<Song>? AddToFavoritesRequested;
        public event EventHandler<Song>? DownloadRequested;
        public event EventHandler? ViewAllRequested;

        public SongsCarousel()
        {
            this.InitializeComponent();
            Songs = new ObservableCollection<Song>();
        }

        private static void OnTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongsCarousel carousel && e.NewValue is string title)
            {
                carousel.TitleText.Text = title;
            }
        }

        private static void OnShowViewAllChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongsCarousel carousel && e.NewValue is bool show)
            {
                carousel.ViewAllButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ViewAllButton_Click(object sender, RoutedEventArgs e)
        {
            ViewAllRequested?.Invoke(this, EventArgs.Empty);
        }

        private void SongCard_PlayRequested(object? sender, Song e)
        {
            PlayRequested?.Invoke(this, e);
        }

        private void SongCard_AddToFavoritesRequested(object? sender, Song e)
        {
            AddToFavoritesRequested?.Invoke(this, e);
        }

        private void SongCard_DownloadRequested(object? sender, Song e)
        {
            DownloadRequested?.Invoke(this, e);
        }
    }
}
