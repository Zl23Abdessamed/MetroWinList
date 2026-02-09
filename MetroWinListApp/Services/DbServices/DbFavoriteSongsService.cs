using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbFavoriteSongsService
    {
        Task<FavoriteSong?> GetFavoriteSongByIdAsync(string id);
        Task<FavoriteSong?> GetFavoriteSongBySongIdAsync(string songId);
        Task<FavoriteSong> GetOrCreateFavoriteSongAsync(FavoriteSong favoriteSong);
        Task<bool> FavoriteSongExistsAsync(string id);
        Task<bool> IsSongFavoriteAsync(string songId);
        Task DeleteFavoriteSongAsync(string id);
        Task DeleteFavoriteSongBySongIdAsync(string songId);
        Task<List<FavoriteSong>> GetAllFavoriteSongsAsync();
    }

    public class DbFavoriteSongsService(AppDbContext context) : IDbFavoriteSongsService
    {
        private readonly AppDbContext _context = context;

        public async Task<FavoriteSong?> GetFavoriteSongByIdAsync(string id)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.Id == id);

            return existing;
        }

        public async Task<FavoriteSong?> GetFavoriteSongBySongIdAsync(string songId)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.SongId == songId);

            return existing;
        }

        public async Task<FavoriteSong> GetOrCreateFavoriteSongAsync(FavoriteSong favoriteSong)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.SongId == favoriteSong.SongId);

            if (existing != null)
                return existing;

            _context.FavoriteSongs.Add(favoriteSong);
            await _context.SaveChangesAsync();

            return favoriteSong;
        }

        public async Task<bool> FavoriteSongExistsAsync(string id)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.Id == id);
            if (existing != null) return true;
            return false;
        }

        public async Task<bool> IsSongFavoriteAsync(string songId)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.SongId == songId);
            if (existing != null) return true;
            return false;
        }

        public async Task DeleteFavoriteSongAsync(string id)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.Id == id);
            if (existing != null)
            {
                _context.FavoriteSongs.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task DeleteFavoriteSongBySongIdAsync(string songId)
        {
            var existing = await _context.FavoriteSongs
                .FirstOrDefaultAsync(fs => fs.SongId == songId);
            if (existing != null)
            {
                _context.FavoriteSongs.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<List<FavoriteSong>> GetAllFavoriteSongsAsync()
        {
            return await _context.FavoriteSongs
                .OrderByDescending(fs => fs.AddedAt)
                .ToListAsync();
        }
    }
}
