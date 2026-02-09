using MetroWinListDb.Enums;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MetroWinListDb.Models
{
    public class Song
    {
        [Key , Required] 
        public string Id { get; set; } = string.Empty;
        [Required]
        public string VideoId { get; set; } = string.Empty;
        [Required]
        public string Title { get; set; } = string.Empty;
        public string Duration { get; set; } = string.Empty;
        public int? Year { get; set; }
        public long? Views { get; set; }
        public Album Album { get; set; } = new Album();
        public List<Artist> Artists { get; set; } = [];
        public List<Thumbnail> Thumbnails { get; set; } = [];

    }
}
