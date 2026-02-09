using System;
using System.ComponentModel.DataAnnotations;

namespace MetroWinListDb.Models
{
    public class PlayHistory
    {
        [Key , Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string SongId { get; set; } = string.Empty;
        [Required]
        public string VideoId { get; set; } = string.Empty;

        [Required]
        public int ListeningTimes { get; set; }
        public DateTime FirstPlayedAt { get; set; }
        public DateTime LastPlayedAt { get; set; }
    }
}
