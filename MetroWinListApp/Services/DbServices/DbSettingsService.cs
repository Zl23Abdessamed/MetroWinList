using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbSettingsService
    {
        Task<AppSettings?> GetSettingByKeyAsync(string key);
        Task<AppSettings> GetOrCreateSettingAsync(AppSettings appSettings);
        Task<bool> SettingExistsAsync(string key);
        Task UpdateSettingAsync(AppSettings appSettings);
        Task DeleteSettingAsync(string key);
    }

    public class DbSettingsService(AppDbContext context) : IDbSettingsService
    {
        private readonly AppDbContext _context = context;

        public async Task<AppSettings?> GetSettingByKeyAsync(string key)
        {
            var existing = await _context.AppSettings
                .FirstOrDefaultAsync(s => s.Key == key);

            return existing;
        }

        public async Task<AppSettings> GetOrCreateSettingAsync(AppSettings appSettings)
        {
            var existing = await _context.AppSettings
                .FirstOrDefaultAsync(s => s.Key == appSettings.Key);

            if (existing != null)
                return existing;

            _context.AppSettings.Add(appSettings);
            await _context.SaveChangesAsync();

            return appSettings;
        }

        public async Task<bool> SettingExistsAsync(string key)
        {
            var existing = await _context.AppSettings
                .FirstOrDefaultAsync(s => s.Key == key);
            if (existing != null) return true;
            return false;
        }

        public async Task UpdateSettingAsync(AppSettings appSettings)
        {
            _context.AppSettings.Update(appSettings);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteSettingAsync(string key)
        {
            var existing = await _context.AppSettings
                .FirstOrDefaultAsync(s => s.Key == key);
            if (existing != null)
            {
                _context.AppSettings.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }
    }
}
