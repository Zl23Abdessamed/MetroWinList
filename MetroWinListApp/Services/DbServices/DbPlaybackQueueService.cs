using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbPlaybackQueueService
    {
        Task<PlaybackQueueItem?> GetQueueItemByIdAsync(string id);
        Task<PlaybackQueueItem?> GetQueueItemBySongIdAsync(string songId);
        Task<PlaybackQueueItem?> GetCurrentQueueItemAsync();
        Task<List<PlaybackQueueItem>> GetAllQueueItemsAsync();
        Task<PlaybackQueueItem> GetOrCreateQueueItemAsync(PlaybackQueueItem queueItem);
        Task<bool> QueueItemExistsAsync(string id);
        Task UpdateQueueItemAsync(PlaybackQueueItem queueItem);
        Task DeleteQueueItemAsync(string id);
        Task ClearQueueAsync();
    }

    public class DbPlaybackQueueService(AppDbContext context) : IDbPlaybackQueueService
    {
        private readonly AppDbContext _context = context;

        public async Task<PlaybackQueueItem?> GetQueueItemByIdAsync(string id)
        {
            var existing = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.Id == id);

            return existing;
        }

        public async Task<PlaybackQueueItem?> GetQueueItemBySongIdAsync(string songId)
        {
            var existing = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.SongId == songId);

            return existing;
        }

        public async Task<PlaybackQueueItem?> GetCurrentQueueItemAsync()
        {
            var current = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.IsCurrent == true);

            return current;
        }

        public async Task<List<PlaybackQueueItem>> GetAllQueueItemsAsync()
        {
            var items = await _context.PlaybackQueueItems
                .OrderBy(pq => pq.OrderIndex)
                .ToListAsync();

            return items;
        }

        public async Task<PlaybackQueueItem> GetOrCreateQueueItemAsync(PlaybackQueueItem queueItem)
        {
            var existing = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.SongId == queueItem.SongId);

            if (existing != null)
                return existing;

            _context.PlaybackQueueItems.Add(queueItem);
            await _context.SaveChangesAsync();

            return queueItem;
        }

        public async Task<bool> QueueItemExistsAsync(string id)
        {
            var existing = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.Id == id);
            if (existing != null) return true;
            return false;
        }

        public async Task UpdateQueueItemAsync(PlaybackQueueItem queueItem)
        {
            _context.PlaybackQueueItems.Update(queueItem);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteQueueItemAsync(string id)
        {
            var existing = await _context.PlaybackQueueItems
                .FirstOrDefaultAsync(pq => pq.Id == id);
            if (existing != null)
            {
                _context.PlaybackQueueItems.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task ClearQueueAsync()
        {
            var allItems = await _context.PlaybackQueueItems.ToListAsync();
            _context.PlaybackQueueItems.RemoveRange(allItems);
            await _context.SaveChangesAsync();
        }
    }
}
