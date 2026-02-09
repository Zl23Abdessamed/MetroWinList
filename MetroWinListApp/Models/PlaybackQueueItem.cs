using System;
using System.ComponentModel.DataAnnotations;


namespace MetroWinListDb.Models
{
    public class PlaybackQueueItem
    {
        [Key, Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string SongId { get; set; } = string.Empty;
        [Required]
        public int OrderIndex { get; set; }
        public bool IsCurrent { get; set; }

        public DateTime AddedAt { get; set; }
    }
}
