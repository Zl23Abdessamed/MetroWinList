using System;
using System.ComponentModel.DataAnnotations;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinListDb.Models
{
    public class DownloadedSong
    {
        [Key , Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string SongId { get; set; } = string.Empty;
        [Required]
        public string VideoId { get; set; } = string.Empty;
        [Required]
        public DownloadStatus Status { get; set; } = DownloadStatus.Pending;
        public DateTime CreatedAt { get; set; }

        public DateTime CompletedAt { get; set; }
    }
}
