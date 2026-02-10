using System;
using System.ComponentModel.DataAnnotations;

namespace MetroWinListDb.Models
{
    public class AiRecommendation
    {
        [Key, Required]
        public string Id { get; set; } = string.Empty;

        [Required]
        public string Title { get; set; } = string.Empty;

        public string Artist { get; set; } = string.Empty;

        public string Reason { get; set; } = string.Empty;

        public string YouTubeQuery { get; set; } = string.Empty;

        public string SourceType { get; set; } = string.Empty; // "library" or "similar"

        public string SourceQuery { get; set; } = string.Empty; // YouTube URL for "similar" type

        public DateTime CreatedAt { get; set; }
    }
}
