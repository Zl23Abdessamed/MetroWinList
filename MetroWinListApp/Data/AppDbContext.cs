using MetroWinListDb.Enums;
using MetroWinListDb.Models;
using Microsoft.EntityFrameworkCore;


namespace MetroWinListDb.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<Song> Songs => Set<Song>();
        public DbSet<Playlist> Playlists => Set<Playlist>();
        public DbSet<PlayHistory> PlayHistory => Set<PlayHistory>();
        public DbSet<DownloadedSong> DownloadedSongs => Set<DownloadedSong>();
        public DbSet<AppSettings> AppSettings => Set<AppSettings>();
        public DbSet<FavoriteSong> FavoriteSongs => Set<FavoriteSong>();
        public DbSet<PlaylistSong> PlaylistSongs => Set<PlaylistSong>();
        public DbSet<PlaybackQueueItem> PlaybackQueueItems => Set<PlaybackQueueItem>();
        public DbSet<AiRecommendation> AiRecommendations => Set<AiRecommendation>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Ignore<Thumbnail>();
            modelBuilder.Ignore<Artist>();
            modelBuilder.Ignore<Album>();

            modelBuilder.Entity<AppSettings>().HasKey(AppSettings => AppSettings.Key);

            modelBuilder.Entity<PlaylistSong>()
                .HasIndex(ps => new { ps.PlaylistId, ps.SongId }).IsUnique();

            modelBuilder.Entity<PlaylistSong>().HasIndex(ps => ps.PlaylistId);

            modelBuilder.Entity<Song>().HasKey(Song => Song.Id);

            modelBuilder.Entity<PlayHistory>()
                .HasIndex(ph => new { ph.SongId , ph.VideoId }).IsUnique();

            modelBuilder.Entity<FavoriteSong>().HasIndex(fs => fs.SongId).IsUnique();

            modelBuilder.Entity<DownloadedSong>()
                .HasIndex(ds => new { ds.SongId , ds.VideoId }).IsUnique();

            modelBuilder.Entity<PlaybackQueueItem>()
                .HasIndex(pq => pq.OrderIndex).IsUnique();

            modelBuilder.Entity<PlaybackQueueItem>()
                .HasIndex(pq => pq.IsCurrent);

        }

    }
}
