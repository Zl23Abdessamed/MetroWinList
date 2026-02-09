using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbSongsService
    {
        Task<Song?> GetSongByIdAsync(string songId);
        Task<Song?> GetSongByVideoIdAsync(string videoId);
        Task<Song> GetOrCreateSongAsync(Song song);
        Task<bool> SongExistsAsync(string songId);
    }

    public class DbSongsService(AppDbContext context) : IDbSongsService
    {
        private readonly AppDbContext _context = context;

        public async Task<Song?> GetSongByIdAsync(string songId)
        {
            var existing = await _context.Songs
                .FirstOrDefaultAsync(s => s.Id == songId);

            return existing;
        }

        public async Task<Song?> GetSongByVideoIdAsync(string videoId)
        {
            var existing = await _context.Songs
                            .FirstOrDefaultAsync(s => s.VideoId == videoId);

            return existing;
        }

        public async Task<Song> GetOrCreateSongAsync(Song song)
        {
            var existing = await _context.Songs
                .FirstOrDefaultAsync(s => s.VideoId == song.VideoId);

            if (existing != null)
                return existing;

            _context.Songs.Add(song);
            await _context.SaveChangesAsync();

            return song;
        }

        public async Task<bool> SongExistsAsync(string songId)
        {
            var existing = await _context.Songs
                            .FirstOrDefaultAsync(s => s.Id == songId);
            if(existing != null) return true;
            return false;
        }
    }
}
