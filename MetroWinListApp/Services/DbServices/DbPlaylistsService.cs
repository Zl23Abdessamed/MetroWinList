using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbPlaylistsService
    {
        Task<Playlist?> GetPlaylistByIdAsync(string playlistId);
        Task<Playlist> GetOrCreatePlaylistAsync(Playlist playlist);
        Task<bool> PlaylistExistsAsync(string playlistId);
        Task UpdatePlaylistAsync(Playlist playlist);
        Task DeletePlaylistAsync(string playlistId);
        Task<PlaylistSong> AddSongToPlaylistAsync(PlaylistSong playlistSong);
        Task<List<PlaylistSong>> GetSongsFromPlaylistByPlaylistIdAsync(string playlistId);
        Task<List<PlaylistSong>> GetSongPlaylistsOccurancesBySongIdAsync(string songId);
        Task<List<PlaylistSong>> GetSongPlaylistsOccurancesBySongVideoIdAsync(string videoId);
        Task DeleteSongFromPlaylistAsync(string playlistId, string songId);
        Task<List<Playlist>> GetAllPlaylistsAsync();
    }

    public class DbPlaylistsService(AppDbContext context) : IDbPlaylistsService
    {
        private readonly AppDbContext _context = context;

        public async Task<Playlist?> GetPlaylistByIdAsync(string playlistId)
        {
            var existing = await _context.Playlists
                .FirstOrDefaultAsync(p => p.Id == playlistId);

            return existing;
        }

        public async Task<Playlist> GetOrCreatePlaylistAsync(Playlist playlist)
        {
            var existing = await _context.Playlists
                .FirstOrDefaultAsync(p => p.Id == playlist.Id);

            if (existing != null)
                return existing;

            _context.Playlists.Add(playlist);
            await _context.SaveChangesAsync();

            return playlist;
        }

        public async Task<bool> PlaylistExistsAsync(string playlistId)
        {
            var existing = await _context.Playlists
                .FirstOrDefaultAsync(p => p.Id == playlistId);
            if (existing != null) return true;
            return false;
        }

        public async Task UpdatePlaylistAsync(Playlist playlist)
        {
            _context.Playlists.Update(playlist);
            await _context.SaveChangesAsync();
        }

        public async Task DeletePlaylistAsync(string playlistId)
        {
            var existing = await _context.Playlists
                .FirstOrDefaultAsync(p => p.Id == playlistId);
            if (existing != null)
            {
                _context.Playlists.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<PlaylistSong> AddSongToPlaylistAsync(PlaylistSong playlistSong)
        {
            var existing = await _context.PlaylistSongs
                .FirstOrDefaultAsync(ps => ps.PlaylistId == playlistSong.PlaylistId && ps.SongId == playlistSong.SongId);

            if (existing != null)
                return existing;

            _context.PlaylistSongs.Add(playlistSong);
            await _context.SaveChangesAsync();

            return playlistSong;
        }

        public async Task<List<PlaylistSong>> GetSongsFromPlaylistByPlaylistIdAsync(string playlistId)
        {
            var songs = await _context.PlaylistSongs
                .Where(ps => ps.PlaylistId == playlistId)
                .OrderBy(ps => ps.OrderIndex)
                .ToListAsync();

            return songs;
        }

        public async Task<List<PlaylistSong>> GetSongPlaylistsOccurancesBySongIdAsync(string songId)
        {
            var playlists = await _context.PlaylistSongs
                .Where(ps => ps.SongId == songId)
                .ToListAsync();

            return playlists;
        }

        public async Task<List<PlaylistSong>> GetSongPlaylistsOccurancesBySongVideoIdAsync(string videoId)
        {
            var song = await _context.Songs
                .FirstOrDefaultAsync(s => s.VideoId == videoId);

            if (song == null)
                return [];

            var playlists = await _context.PlaylistSongs
                .Where(ps => ps.SongId == song.Id)
                .ToListAsync();

            return playlists;
        }

        public async Task DeleteSongFromPlaylistAsync(string playlistId, string songId)
        {
            var existing = await _context.PlaylistSongs
                .FirstOrDefaultAsync(ps => ps.PlaylistId == playlistId && ps.SongId == songId);
            if (existing != null)
            {
                _context.PlaylistSongs.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<List<Playlist>> GetAllPlaylistsAsync()
        {
            return await _context.Playlists
                .OrderByDescending(p => p.UpdatedAt)
                .ToListAsync();
        }
    }
}
