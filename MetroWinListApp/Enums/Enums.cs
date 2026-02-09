

namespace MetroWinListDb.Enums
{
    public class Enums
    {
        public enum Theme
        {
            Light,
            Dark,
            System
        }

        public enum DownloadStatus
        {
            Pending, 
            Downloading, 
            Completed, 
            Failed
        }

        public enum SongStatus
        {
            Streaming,
            Downloaded,
            Unavailable
        }

        public enum PlaybackState
        {
            Playing,
            Paused,
            Stopped
        }

        public enum SearchFilter
        {
            All,
            Songs,
            Albums,
            Artists,
        }

        public enum RepeatMode
        {
            Off,
            One,
            All
        }

    }

    public class Thumbnail
    {
        public string Url { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }

    }

    public class Artist
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class Album
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
