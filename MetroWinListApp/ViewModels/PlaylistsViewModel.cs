using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinListDb.Models;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.ViewModels
{
    public partial class PlaylistsViewModel : ObservableObject
    {
        private readonly IDbPlaylistsService _playlistsService;
        private readonly IDbSongsService _songsService;
        private readonly PlaybackService _playbackService;

        [ObservableProperty]
        private ObservableCollection<PlaylistViewModel> _playlists = [];

        [ObservableProperty]
        private PlaylistViewModel? _selectedPlaylist;

        [ObservableProperty]
        private ObservableCollection<Song> _playlistSongs = [];

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private bool _isCreatingPlaylist;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private string _newPlaylistTitle = string.Empty;

        [ObservableProperty]
        private string _newPlaylistDescription = string.Empty;

        public PlaylistsViewModel(
            IDbPlaylistsService playlistsService,
            IDbSongsService songsService,
            PlaybackService playbackService)
        {
            _playlistsService = playlistsService;
            _songsService = songsService;
            _playbackService = playbackService;
        }

        [RelayCommand]
        private async Task LoadPlaylistsAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                Playlists.Clear();
                
                var allPlaylists = await _playlistsService.GetAllPlaylistsAsync();

                foreach (var playlist in allPlaylists)
                {
                    var songsInPlaylist = await _playlistsService.GetSongsFromPlaylistByPlaylistIdAsync(playlist.Id);
                    
                    var playlistVm = new PlaylistViewModel
                    {
                        Id = playlist.Id,
                        Title = playlist.Title,
                        Description = playlist.Description,
                        CreatedAt = playlist.CreatedAt,
                        UpdatedAt = playlist.UpdatedAt,
                        SongCount = songsInPlaylist.Count
                    };

                    Playlists.Add(playlistVm);
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load playlists: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task SelectPlaylistAsync(PlaylistViewModel playlistVm)
        {
            SelectedPlaylist = playlistVm;
            await LoadPlaylistSongsAsync(playlistVm.Id);
        }

        [RelayCommand]
        private async Task LoadPlaylistSongsAsync(string playlistId)
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                PlaylistSongs.Clear();

                var playlistSongs = await _playlistsService.GetSongsFromPlaylistByPlaylistIdAsync(playlistId);

                foreach (var ps in playlistSongs.OrderBy(p => p.OrderIndex))
                {
                    var song = await _songsService.GetSongByIdAsync(ps.SongId);
                    if (song != null)
                    {
                        PlaylistSongs.Add(song);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load playlist songs: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void ShowCreatePlaylistDialog()
        {
            IsCreatingPlaylist = true;
            NewPlaylistTitle = string.Empty;
            NewPlaylistDescription = string.Empty;
        }

        [RelayCommand]
        private void CancelCreatePlaylist()
        {
            IsCreatingPlaylist = false;
            NewPlaylistTitle = string.Empty;
            NewPlaylistDescription = string.Empty;
        }

        [RelayCommand]
        private async Task CreatePlaylistAsync()
        {
            if (string.IsNullOrWhiteSpace(NewPlaylistTitle))
            {
                ErrorMessage = "Playlist title is required";
                return;
            }

            try
            {
                var playlist = new Playlist
                {
                    Id = Guid.NewGuid().ToString(),
                    Title = NewPlaylistTitle,
                    Description = NewPlaylistDescription,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await _playlistsService.GetOrCreatePlaylistAsync(playlist);

                var playlistVm = new PlaylistViewModel
                {
                    Id = playlist.Id,
                    Title = playlist.Title,
                    Description = playlist.Description,
                    CreatedAt = playlist.CreatedAt,
                    UpdatedAt = playlist.UpdatedAt,
                    SongCount = 0
                };

                Playlists.Add(playlistVm);

                IsCreatingPlaylist = false;
                NewPlaylistTitle = string.Empty;
                NewPlaylistDescription = string.Empty;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to create playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task UpdatePlaylistAsync(Playlist playlist)
        {
            try
            {
                playlist.UpdatedAt = DateTime.UtcNow;
                await _playlistsService.UpdatePlaylistAsync(playlist);

                var playlistVm = Playlists.FirstOrDefault(p => p.Id == playlist.Id);
                if (playlistVm != null)
                {
                    playlistVm.Title = playlist.Title;
                    playlistVm.Description = playlist.Description;
                    playlistVm.UpdatedAt = playlist.UpdatedAt;
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to update playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task DeletePlaylistAsync(PlaylistViewModel playlistVm)
        {
            try
            {
                await _playlistsService.DeletePlaylistAsync(playlistVm.Id);
                Playlists.Remove(playlistVm);

                if (SelectedPlaylist?.Id == playlistVm.Id)
                {
                    SelectedPlaylist = null;
                    PlaylistSongs.Clear();
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to delete playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task AddSongToPlaylistAsync(AddSongToPlaylistParameter parameter)
        {
            try
            {
                var maxOrderIndex = 0;
                var existingSongs = await _playlistsService.GetSongsFromPlaylistByPlaylistIdAsync(parameter.PlaylistId);
                if (existingSongs.Count > 0)
                {
                    maxOrderIndex = existingSongs.Max(s => s.OrderIndex);
                }

                var playlistSong = new PlaylistSong
                {
                    Id = Guid.NewGuid().ToString(),
                    PlaylistId = parameter.PlaylistId,
                    SongId = parameter.Song.Id,
                    OrderIndex = maxOrderIndex + 1,
                    AddedAt = DateTime.UtcNow
                };

                await _playlistsService.AddSongToPlaylistAsync(playlistSong);

                if (SelectedPlaylist?.Id == parameter.PlaylistId)
                {
                    PlaylistSongs.Add(parameter.Song);
                }

                var playlist = Playlists.FirstOrDefault(p => p.Id == parameter.PlaylistId);
                if (playlist != null)
                {
                    playlist.SongCount++;
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to add song to playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task RemoveSongFromPlaylistAsync(Song song)
        {
            if (SelectedPlaylist == null) return;

            try
            {
                await _playlistsService.DeleteSongFromPlaylistAsync(SelectedPlaylist.Id, song.Id);
                PlaylistSongs.Remove(song);

                var playlist = Playlists.FirstOrDefault(p => p.Id == SelectedPlaylist.Id);
                if (playlist != null && playlist.SongCount > 0)
                {
                    playlist.SongCount--;
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to remove song from playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlayPlaylistAsync(PlaylistViewModel playlistVm)
        {
            if (playlistVm == null || playlistVm.SongCount == 0)
            {
                ErrorMessage = "Playlist is empty";
                return;
            }

            try
            {
                var playlistSongs = await _playlistsService.GetSongsFromPlaylistByPlaylistIdAsync(playlistVm.Id);
                var songs = new System.Collections.Generic.List<Song>();

                foreach (var ps in playlistSongs.OrderBy(p => p.OrderIndex))
                {
                    var song = await _songsService.GetSongByIdAsync(ps.SongId);
                    if (song != null)
                    {
                        songs.Add(song);
                    }
                }

                if (songs.Count > 0)
                {
                    await _playbackService.PlaySongsAsync(songs);
                }
                else
                {
                    ErrorMessage = "No songs found in playlist";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play playlist: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task PlaySongAsync(Song song)
        {
            try
            {
                await _playbackService.PlaySongAsync(song);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to play song: {ex.Message}";
            }
        }
    }

    public partial class PlaylistViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _id = string.Empty;

        [ObservableProperty]
        private string _title = string.Empty;

        [ObservableProperty]
        private string _description = string.Empty;

        [ObservableProperty]
        private int _songCount;

        [ObservableProperty]
        private DateTime _createdAt;

        [ObservableProperty]
        private DateTime _updatedAt;
    }

    public class AddSongToPlaylistParameter
    {
        public string PlaylistId { get; set; } = string.Empty;
        public Song Song { get; set; } = null!;
    }
}
