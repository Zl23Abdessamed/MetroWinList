using MetroWinListDb.Data;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MetroWinList.Services.DbServices
{
    public interface IDbAiRecommendationsService
    {
        Task<List<AiRecommendation>> GetAllRecommendationsAsync();
        Task<List<AiRecommendation>> GetRecommendationsBySourceTypeAsync(string sourceType);
        Task<List<AiRecommendation>> GetRecommendationsBySourceQueryAsync(string sourceQuery);
        Task<AiRecommendation> AddRecommendationAsync(AiRecommendation recommendation);
        Task AddRecommendationsAsync(List<AiRecommendation> recommendations);
        Task DeleteRecommendationAsync(string id);
        Task ClearRecommendationsBySourceTypeAsync(string sourceType);
        Task ClearAllRecommendationsAsync();
    }

    public class DbAiRecommendationsService(AppDbContext context) : IDbAiRecommendationsService
    {
        private readonly AppDbContext _context = context;

        public async Task<List<AiRecommendation>> GetAllRecommendationsAsync()
        {
            return await _context.AiRecommendations
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<AiRecommendation>> GetRecommendationsBySourceTypeAsync(string sourceType)
        {
            return await _context.AiRecommendations
                .Where(r => r.SourceType == sourceType)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<AiRecommendation>> GetRecommendationsBySourceQueryAsync(string sourceQuery)
        {
            return await _context.AiRecommendations
                .Where(r => r.SourceQuery == sourceQuery)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<AiRecommendation> AddRecommendationAsync(AiRecommendation recommendation)
        {
            _context.AiRecommendations.Add(recommendation);
            await _context.SaveChangesAsync();
            return recommendation;
        }

        public async Task AddRecommendationsAsync(List<AiRecommendation> recommendations)
        {
            _context.AiRecommendations.AddRange(recommendations);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteRecommendationAsync(string id)
        {
            var recommendation = await _context.AiRecommendations.FindAsync(id);
            if (recommendation != null)
            {
                _context.AiRecommendations.Remove(recommendation);
                await _context.SaveChangesAsync();
            }
        }

        public async Task ClearRecommendationsBySourceTypeAsync(string sourceType)
        {
            var items = await _context.AiRecommendations
                .Where(r => r.SourceType == sourceType)
                .ToListAsync();

            _context.AiRecommendations.RemoveRange(items);
            await _context.SaveChangesAsync();
        }

        public async Task ClearAllRecommendationsAsync()
        {
            _context.AiRecommendations.RemoveRange(_context.AiRecommendations);
            await _context.SaveChangesAsync();
        }
    }
}
