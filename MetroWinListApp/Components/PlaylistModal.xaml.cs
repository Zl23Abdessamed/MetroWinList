using MetroWinListDb.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Threading.Tasks;

namespace MetroWinList.Components
{
    public sealed partial class PlaylistModal : UserControl
    {
        private Playlist? _currentPlaylist;
        private bool _isEditMode;

        public event EventHandler<Playlist>? PlaylistCreated;
        public event EventHandler<Playlist>? PlaylistUpdated;
        public event EventHandler<string>? PlaylistDeleted;

        public PlaylistModal()
        {
            this.InitializeComponent();
        }

        public async Task ShowCreateDialogAsync(XamlRoot xamlRoot)
        {
            _isEditMode = false;
            _currentPlaylist = null;

            CreateEditDialog.Title = "Create Playlist";
            CreateEditDialog.XamlRoot = xamlRoot;
            
            PlaylistTitleTextBox.Text = string.Empty;
            PlaylistDescriptionTextBox.Text = string.Empty;
            TitleErrorText.Visibility = Visibility.Collapsed;

            await CreateEditDialog.ShowAsync();
        }

        public async Task ShowEditDialogAsync(Playlist playlist, XamlRoot xamlRoot)
        {
            _isEditMode = true;
            _currentPlaylist = playlist;

            CreateEditDialog.Title = "Edit Playlist";
            CreateEditDialog.XamlRoot = xamlRoot;
            
            PlaylistTitleTextBox.Text = playlist.Title;
            PlaylistDescriptionTextBox.Text = playlist.Description;
            TitleErrorText.Visibility = Visibility.Collapsed;

            await CreateEditDialog.ShowAsync();
        }

        public async Task ShowDeleteDialogAsync(Playlist playlist, XamlRoot xamlRoot)
        {
            _currentPlaylist = playlist;

            DeleteDialog.XamlRoot = xamlRoot;
            DeletePlaylistNameRun.Text = playlist.Title;

            await DeleteDialog.ShowAsync();
        }

        private void CreateEditDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            var deferral = args.GetDeferral();

            try
            {
                var title = PlaylistTitleTextBox.Text.Trim();

                if (string.IsNullOrWhiteSpace(title))
                {
                    TitleErrorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                    return;
                }

                var description = PlaylistDescriptionTextBox.Text.Trim();

                if (_isEditMode && _currentPlaylist != null)
                {
                    _currentPlaylist.Title = title;
                    _currentPlaylist.Description = description;
                    _currentPlaylist.UpdatedAt = DateTime.UtcNow;

                    PlaylistUpdated?.Invoke(this, _currentPlaylist);
                }
                else
                {
                    var newPlaylist = new Playlist
                    {
                        Id = Guid.NewGuid().ToString(),
                        Title = title,
                        Description = description,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    PlaylistCreated?.Invoke(this, newPlaylist);
                }
            }
            finally
            {
                deferral.Complete();
            }
        }

        private void CreateEditDialog_CloseButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            // Dialog will close
        }

        private void DeleteDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            if (_currentPlaylist != null)
            {
                PlaylistDeleted?.Invoke(this, _currentPlaylist.Id);
            }
        }

        private void DeleteDialog_CloseButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            // Dialog will close
        }

        private void PlaylistTitleTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(PlaylistTitleTextBox.Text))
            {
                TitleErrorText.Visibility = Visibility.Collapsed;
            }
        }
    }
}
