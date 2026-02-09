using System;
using System.ComponentModel.DataAnnotations;


namespace MetroWinListDb.Models
{
    public class FavoriteSong
    {
        [Key , Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string SongId { get; set; } = string.Empty;
        public DateTime AddedAt { get; set; }

    }
}
