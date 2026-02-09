using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbPlayHistoryService
    {
        Task<PlayHistory?> GetPlayHistoryByIdAsync(string id);
        Task<PlayHistory?> GetPlayHistoryBySongIdAsync(string songId);
        Task<PlayHistory?> GetPlayHistoryByVideoIdAsync(string videoId);
        Task<PlayHistory> GetOrCreatePlayHistoryAsync(PlayHistory playHistory);
        Task<bool> PlayHistoryExistsAsync(string id);
        Task UpdatePlayHistoryAsync(PlayHistory playHistory);
    }

    public class DbPlayHistoryService(AppDbContext context) : IDbPlayHistoryService
    {
        private readonly AppDbContext _context = context;

        public async Task<PlayHistory?> GetPlayHistoryByIdAsync(string id)
        {
            var existing = await _context.PlayHistory
                .FirstOrDefaultAsync(ph => ph.Id == id);

            return existing;
        }

        public async Task<PlayHistory?> GetPlayHistoryBySongIdAsync(string songId)
        {
            var existing = await _context.PlayHistory
                .FirstOrDefaultAsync(ph => ph.SongId == songId);

            return existing;
        }

        public async Task<PlayHistory?> GetPlayHistoryByVideoIdAsync(string videoId)
        {
            var existing = await _context.PlayHistory
                .FirstOrDefaultAsync(ph => ph.VideoId == videoId);

            return existing;
        }

        public async Task<PlayHistory> GetOrCreatePlayHistoryAsync(PlayHistory playHistory)
        {
            var existing = await _context.PlayHistory
                .FirstOrDefaultAsync(ph => ph.SongId == playHistory.SongId);

            if (existing != null)
                return existing;

            _context.PlayHistory.Add(playHistory);
            await _context.SaveChangesAsync();

            return playHistory;
        }

        public async Task<bool> PlayHistoryExistsAsync(string id)
        {
            var existing = await _context.PlayHistory
                .FirstOrDefaultAsync(ph => ph.Id == id);
            if (existing != null) return true;
            return false;
        }

        public async Task UpdatePlayHistoryAsync(PlayHistory playHistory)
        {
            _context.PlayHistory.Update(playHistory);
            await _context.SaveChangesAsync();
        }
    }
}
