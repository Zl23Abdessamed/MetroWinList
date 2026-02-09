using System;
using System.ComponentModel.DataAnnotations;


namespace MetroWinListDb.Models
{
    public class PlaylistSong
    {
        [Key , Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string PlaylistId { get; set; } = string.Empty;
        [Required]
        public string SongId { get; set; } = string.Empty;
        public int OrderIndex { get; set; }
        public DateTime AddedAt { get; set; }
    }
}
