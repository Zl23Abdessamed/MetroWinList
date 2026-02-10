using MetroWinList.Services.DbServices;
using MetroWinListDb.Models;
using Google.GenAI;
using Google.GenAI.Types;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MetroWinList.Services.AppServices
{
    public class AiRecommendationsService
    {
        private readonly IDbPlayHistoryService _playHistoryService;
        private readonly IDbFavoriteSongsService _favoritesService;
        private readonly IDbDownloadsService _downloadsService;
        private readonly IDbSongsService _songsService;
        private readonly IDbSettingsService _settingsService;
        private readonly IDbAiRecommendationsService _recommendationsService;

        private const string ApiKeySettingKey = "GeminiApiKey";
        private const string ModelName = "gemini-2.5-flash-lite";

        public AiRecommendationsService(
            IDbPlayHistoryService playHistoryService,
            IDbFavoriteSongsService favoritesService,
            IDbDownloadsService downloadsService,
            IDbSongsService songsService,
            IDbSettingsService settingsService,
            IDbAiRecommendationsService recommendationsService)
        {
            _playHistoryService = playHistoryService;
            _favoritesService = favoritesService;
            _downloadsService = downloadsService;
            _songsService = songsService;
            _settingsService = settingsService;
            _recommendationsService = recommendationsService;
        }

        public async Task<string?> GetApiKeyAsync()
        {
            var setting = await _settingsService.GetSettingByKeyAsync(ApiKeySettingKey);
            return setting?.Value;
        }

        public async Task SaveApiKeyAsync(string apiKey)
        {
            var existing = await _settingsService.GetSettingByKeyAsync(ApiKeySettingKey);
            if (existing != null)
            {
                existing.Value = apiKey;
                await _settingsService.UpdateSettingAsync(existing);
            }
            else
            {
                await _settingsService.GetOrCreateSettingAsync(new AppSettings
                {
                    Key = ApiKeySettingKey,
                    Value = apiKey
                });
            }
        }

        public async Task<bool> HasApiKeyAsync()
        {
            var key = await GetApiKeyAsync();
            return !string.IsNullOrWhiteSpace(key);
        }

        /// <summary>
        /// Get recommendations based on the user's library (play history, favorites, downloads).
        /// </summary>
        public async Task<List<AiRecommendation>> GetLibraryRecommendationsAsync()
        {
            var apiKey = await GetApiKeyAsync();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("Gemini API key is not configured.");

            var prompt = await BuildLibraryPromptAsync();
            var responseText = await CallGeminiAsync(apiKey, prompt);
            var recommendations = ParseRecommendations(responseText, "library", "");

            // Save to database
            await _recommendationsService.ClearRecommendationsBySourceTypeAsync("library");
            if (recommendations.Count > 0)
            {
                await _recommendationsService.AddRecommendationsAsync(recommendations);
            }

            return recommendations;
        }

        /// <summary>
        /// Get recommendations for songs similar to a YouTube URL.
        /// </summary>
        public async Task<List<AiRecommendation>> GetSimilarSongsAsync(string youtubeUrl)
        {
            var apiKey = await GetApiKeyAsync();
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("Gemini API key is not configured.");

            var prompt = BuildSimilarSongsPrompt(youtubeUrl);
            var responseText = await CallGeminiAsync(apiKey, prompt);
            var recommendations = ParseRecommendations(responseText, "similar", youtubeUrl);

            // Save to database
            await _recommendationsService.ClearRecommendationsBySourceTypeAsync("similar");
            if (recommendations.Count > 0)
            {
                await _recommendationsService.AddRecommendationsAsync(recommendations);
            }

            return recommendations;
        }

        private async Task<string> BuildLibraryPromptAsync()
        {
            var sb = new StringBuilder();

            // Gather most played songs
            var allHistory = await _playHistoryService.GetAllPlayHistoryAsync();
            var topPlayed = allHistory
                .OrderByDescending(h => h.ListeningTimes)
                .Take(15)
                .ToList();

            var mostPlayedSongs = new List<string>();
            foreach (var h in topPlayed)
            {
                var song = await _songsService.GetSongByIdAsync(h.SongId);
                if (song != null)
                {
                    var artist = song.Artists?.FirstOrDefault()?.Name ?? "Unknown";
                    mostPlayedSongs.Add($"- \"{song.Title}\" by {artist} (played {h.ListeningTimes} times)");
                }
            }

            // Gather favorites
            var allFavorites = await _favoritesService.GetAllFavoriteSongsAsync();
            var favoriteSongs = new List<string>();
            foreach (var fav in allFavorites.Take(15))
            {
                var song = await _songsService.GetSongByIdAsync(fav.SongId);
                if (song != null)
                {
                    var artist = song.Artists?.FirstOrDefault()?.Name ?? "Unknown";
                    favoriteSongs.Add($"- \"{song.Title}\" by {artist}");
                }
            }

            // Gather downloads
            var allDownloads = await _downloadsService.GetAllDownloadsAsync();
            var downloadedSongs = new List<string>();
            foreach (var dl in allDownloads.Take(15))
            {
                var song = await _songsService.GetSongByIdAsync(dl.SongId);
                if (song != null)
                {
                    var artist = song.Artists?.FirstOrDefault()?.Name ?? "Unknown";
                    downloadedSongs.Add($"- \"{song.Title}\" by {artist}");
                }
            }

            sb.AppendLine("You are a music recommendation AI. Based on the user's listening habits, recommend 10 songs they would enjoy.");
            sb.AppendLine("Recommend songs that are NOT already in their library. Focus on similar genres, moods, and artists.");
            sb.AppendLine();

            if (mostPlayedSongs.Count > 0)
            {
                sb.AppendLine("## Most Played Songs:");
                sb.AppendLine(string.Join("\n", mostPlayedSongs));
                sb.AppendLine();
            }

            if (favoriteSongs.Count > 0)
            {
                sb.AppendLine("## Favorite Songs:");
                sb.AppendLine(string.Join("\n", favoriteSongs));
                sb.AppendLine();
            }

            if (downloadedSongs.Count > 0)
            {
                sb.AppendLine("## Downloaded Songs:");
                sb.AppendLine(string.Join("\n", downloadedSongs));
                sb.AppendLine();
            }

            if (mostPlayedSongs.Count == 0 && favoriteSongs.Count == 0 && downloadedSongs.Count == 0)
            {
                sb.AppendLine("The user has no listening history yet. Recommend 10 popular and diverse songs across different genres.");
                sb.AppendLine();
            }

            sb.AppendLine("Respond ONLY with a valid JSON array. No markdown, no code fences, no extra text.");
            sb.AppendLine("Each object must have: \"title\", \"artist\", \"reason\", \"youtube_query\"");
            sb.AppendLine("\"youtube_query\" should be a search query to find this song on YouTube Music.");
            sb.AppendLine("Example: [{\"title\":\"Song Name\",\"artist\":\"Artist Name\",\"reason\":\"Why this fits\",\"youtube_query\":\"Artist Name Song Name\"}]");

            return sb.ToString();
        }

        private static string BuildSimilarSongsPrompt(string youtubeUrl)
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are a music recommendation AI.");
            sb.AppendLine($"The user shared this YouTube link: {youtubeUrl}");
            sb.AppendLine("Identify what song/video this is, then recommend 10 similar songs based on genre, mood, tempo, and style.");
            sb.AppendLine();
            sb.AppendLine("Respond ONLY with a valid JSON array. No markdown, no code fences, no extra text.");
            sb.AppendLine("Each object must have: \"title\", \"artist\", \"reason\", \"youtube_query\"");
            sb.AppendLine("\"youtube_query\" should be a search query to find this song on YouTube Music.");
            sb.AppendLine("Example: [{\"title\":\"Song Name\",\"artist\":\"Artist Name\",\"reason\":\"Similar vibe and genre\",\"youtube_query\":\"Artist Name Song Name\"}]");

            return sb.ToString();
        }

        private static async Task<string> CallGeminiAsync(string apiKey, string prompt)
        {
            try
            {
                // Create the Gemini client
                var client = new Client(apiKey: apiKey);

                // Configure generation settings for JSON output
                var config = new GenerateContentConfig
                {
                    Temperature = 0.7,
                    TopP = 0.95,
                    TopK = 40,
                    MaxOutputTokens = 2048,
                    ResponseMimeType = "application/json"
                };

                

                // Generate content
                var response = await client.Models.GenerateContentAsync(
                    model: ModelName,
                    contents: prompt,
                    config: config
                );

                // Extract text from response
                var text = response.Candidates?[0]?.Content?.Parts?[0]?.Text ?? "";

                Debug.WriteLine($"[AiRecommendationsService] Gemini response length: {text.Length}");
                return text;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AiRecommendationsService] Error calling Gemini API: {ex.Message}");
                throw new InvalidOperationException($"Failed to get recommendations from Gemini: {ex.Message}", ex);
            }
        }

        private static List<AiRecommendation> ParseRecommendations(string responseText, string sourceType, string sourceQuery)
        {
            var recommendations = new List<AiRecommendation>();

            try
            {
                // Clean up response - remove markdown code fences if present
                var cleaned = responseText.Trim();
                if (cleaned.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                {
                    cleaned = cleaned["```json".Length..];
                }
                else if (cleaned.StartsWith("```"))
                {
                    cleaned = cleaned[3..];
                }
                if (cleaned.EndsWith("```"))
                {
                    cleaned = cleaned[..^3];
                }
                cleaned = cleaned.Trim();

                using var doc = JsonDocument.Parse(cleaned);
                var array = doc.RootElement;

                if (array.ValueKind != JsonValueKind.Array)
                    return recommendations;

                foreach (var item in array.EnumerateArray())
                {
                    var rec = new AiRecommendation
                    {
                        Id = Guid.NewGuid().ToString(),
                        Title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                        Artist = item.TryGetProperty("artist", out var a) ? a.GetString() ?? "" : "",
                        Reason = item.TryGetProperty("reason", out var r) ? r.GetString() ?? "" : "",
                        YouTubeQuery = item.TryGetProperty("youtube_query", out var q) ? q.GetString() ?? "" : "",
                        SourceType = sourceType,
                        SourceQuery = sourceQuery,
                        CreatedAt = DateTime.UtcNow
                    };

                    if (!string.IsNullOrEmpty(rec.Title))
                    {
                        recommendations.Add(rec);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AiRecommendationsService] Failed to parse Gemini response: {ex.Message}");
                Debug.WriteLine($"[AiRecommendationsService] Raw response: {responseText}");
            }

            return recommendations;
        }

    }
}