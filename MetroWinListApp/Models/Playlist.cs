
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MetroWinListDb.Models
{
    public class Playlist
    {
        [Key , Required]
        public string Id { get; set; } = string.Empty;
        [Required]
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }


        //navigation property
        public List<PlaylistSong> PlaylistSongs { get; set; } = [];

    }
}
