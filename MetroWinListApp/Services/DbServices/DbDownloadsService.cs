using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;


namespace MetroWinList.Services.DbServices
{
    public interface IDbDownloadsService
    {
        Task<DownloadedSong?> GetDownloadBySongIdAsync(string songId);
        Task<DownloadedSong?> GetDownloadBySongVideoIdAsync(string videoId);
        Task<DownloadedSong> GetOrCreateDownloadAsync(DownloadedSong song);
        Task<bool> DownloadExistsAsync(string songId);
        Task<List<DownloadedSong>> GetAllDownloadsAsync();
        Task UpdateDownloadStatusAsync(string videoId, DownloadStatus status);
        Task DeleteDownloadAsync(string id);
    }
    public class DbDownloadsService(AppDbContext context) : IDbDownloadsService
    {
        private readonly AppDbContext _context = context;
        public async Task<bool> DownloadExistsAsync(string songId)
        {
            var existing = await _context.DownloadedSongs.FirstOrDefaultAsync(d => d.SongId == songId);
            if (existing != null) return true;
            return false;
            
        }

        public async Task<DownloadedSong?> GetDownloadBySongIdAsync(string songId)
        {
            var existing = await _context.DownloadedSongs.FirstOrDefaultAsync(d => d.SongId == songId);
            return existing;
        }

        public async Task<DownloadedSong?> GetDownloadBySongVideoIdAsync(string videoId)
        {
            var existing = await _context.DownloadedSongs.FirstOrDefaultAsync(d => d.VideoId == videoId);
            return existing;
        }

        public async Task<DownloadedSong> GetOrCreateDownloadAsync(DownloadedSong song)
        {
            var existing = await _context.DownloadedSongs.FirstOrDefaultAsync(d => d.SongId == song.SongId);
            if (existing != null)
                return existing;

            _context.Add(song);
            await _context.SaveChangesAsync();
            return song;
        }

        public async Task<List<DownloadedSong>> GetAllDownloadsAsync()
        {
            return await _context.DownloadedSongs
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();
        }

        public async Task UpdateDownloadStatusAsync(string videoId, DownloadStatus status)
        {
            var download = await _context.DownloadedSongs
                .FirstOrDefaultAsync(d => d.VideoId == videoId);
            
            if (download != null)
            {
                download.Status = status;
                if (status == DownloadStatus.Completed)
                {
                    download.CompletedAt = DateTime.UtcNow;
                }
                await _context.SaveChangesAsync();
            }
        }

        public async Task DeleteDownloadAsync(string id)
        {
            var download = await _context.DownloadedSongs
                .FirstOrDefaultAsync(d => d.Id == id);
            
            if (download != null)
            {
                _context.DownloadedSongs.Remove(download);
                await _context.SaveChangesAsync();
            }
        }
    }
}
