using MetroWinListDb.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace MetroWinList.Components
{
    public sealed partial class SongsTable : UserControl
    {
        public static readonly DependencyProperty SongsProperty =
            DependencyProperty.Register(nameof(Songs), typeof(ObservableCollection<Song>), typeof(SongsTable), 
                new PropertyMetadata(null));

        public static readonly DependencyProperty ShowStatusColumnProperty =
            DependencyProperty.Register(nameof(ShowStatusColumn), typeof(bool), typeof(SongsTable), 
                new PropertyMetadata(false, OnShowStatusColumnChanged));

        public static readonly DependencyProperty ShowListeningTimesColumnProperty =
            DependencyProperty.Register(nameof(ShowListeningTimesColumn), typeof(bool), typeof(SongsTable), 
                new PropertyMetadata(false, OnShowListeningTimesColumnChanged));

        public ObservableCollection<Song> Songs
        {
            get => (ObservableCollection<Song>)GetValue(SongsProperty);
            set => SetValue(SongsProperty, value);
        }

        public bool ShowStatusColumn
        {
            get => (bool)GetValue(ShowStatusColumnProperty);
            set => SetValue(ShowStatusColumnProperty, value);
        }

        public bool ShowListeningTimesColumn
        {
            get => (bool)GetValue(ShowListeningTimesColumnProperty);
            set => SetValue(ShowListeningTimesColumnProperty, value);
        }

        public event EventHandler<Song>? PlayRequested;
        public event EventHandler<Song>? PlayNextRequested;
        public event EventHandler<Song>? AddToQueueRequested;
        public event EventHandler<Song>? AddToFavoritesRequested;
        public event EventHandler<Song>? DownloadRequested;
        public event EventHandler<Song>? ViewDetailsRequested;
        public event EventHandler<Song>? SongPlayRequested;
        public event EventHandler<Song>? SongRemoveRequested;

        public SongsTable()
        {
            this.InitializeComponent();
            Songs = new ObservableCollection<Song>();
        }

        private static void OnShowStatusColumnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongsTable table && e.NewValue is bool show)
            {
                table.StatusColumn.Width = show ? new GridLength(100) : new GridLength(0);
                table.StatusHeader.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static void OnShowListeningTimesColumnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SongsTable table && e.NewValue is bool show)
            {
                table.ListeningTimesColumn.Width = show ? new GridLength(120) : new GridLength(0);
                table.ListeningTimesHeader.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void SongsListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is Song song)
            {
                SongPlayRequested?.Invoke(this, song);
                PlayRequested?.Invoke(this, song);
            }
        }

        private void SongsListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
                return;

            if (args.ItemContainer.ContentTemplateRoot is Grid grid && args.Item is Song song)
            {
                // Find and update the TextBlocks
                var indexTextBlock = FindChild<TextBlock>(grid, "IndexTextBlock");
                if (indexTextBlock != null)
                {
                    indexTextBlock.Text = (args.ItemIndex + 1).ToString();
                }

                var artistTextBlock = FindChild<TextBlock>(grid, "ArtistTextBlock");
                if (artistTextBlock != null)
                {
                    artistTextBlock.Text = song.Artists?.FirstOrDefault()?.Name ?? "Unknown Artist";
                }

                var albumTextBlock = FindChild<TextBlock>(grid, "AlbumTextBlock");
                if (albumTextBlock != null)
                {
                    albumTextBlock.Text = song.Album?.Name ?? "Unknown Album";
                }

                // Update thumbnail
                var thumbnailImage = FindChild<Microsoft.UI.Xaml.Controls.Image>(grid, "ThumbnailImage");
                if (thumbnailImage != null)
                {
                    var thumbnail = song.Thumbnails?.OrderByDescending(t => t.Width).FirstOrDefault();
                    if (thumbnail != null && !string.IsNullOrEmpty(thumbnail.Url))
                    {
                        thumbnailImage.Source = new BitmapImage(new Uri(thumbnail.Url));
                    }
                }
            }
        }

        private T? FindChild<T>(DependencyObject parent, string childName) where T : FrameworkElement
        {
            if (parent == null) return null;

            int childrenCount = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);

                if (child is T typedChild && typedChild.Name == childName)
                {
                    return typedChild;
                }

                var result = FindChild<T>(child, childName);
                if (result != null)
                    return result;
            }

            return null;
        }

        private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (sender is Grid grid)
            {
                var flyout = FlyoutBase.GetAttachedFlyout(grid);
                flyout?.ShowAt(grid);
            }
        }

        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Parent is Grid grid)
            {
                var flyout = FlyoutBase.GetAttachedFlyout(grid);
                flyout?.ShowAt(button);
            }
        }

        private void PlayMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                PlayRequested?.Invoke(this, song);
            }
        }

        private void PlayNextMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                PlayNextRequested?.Invoke(this, song);
            }
        }

        private void AddToQueueMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                AddToQueueRequested?.Invoke(this, song);
            }
        }

        private void AddToFavoritesMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                AddToFavoritesRequested?.Invoke(this, song);
            }
        }

        private void DownloadMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                DownloadRequested?.Invoke(this, song);
            }
        }

        private void ViewDetailsMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                ViewDetailsRequested?.Invoke(this, song);
            }
        }

        private void RemoveMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuFlyoutItem item && item.Tag is Song song)
            {
                SongRemoveRequested?.Invoke(this, song);
            }
        }
    }
}
