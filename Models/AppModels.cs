namespace AliPlayer.Models;

public enum DecoderMode
{
    HWPlus,
    HW,
    SW
}

public enum AppLanguage
{
    FA,
    EN
}

public enum LoopMode
{
    Off,
    One,
    All
}

public class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.FA;
    public DecoderMode Decoder { get; set; } = DecoderMode.HWPlus;
    public int NetworkCachingMs { get; set; } = 1500;
    public string SubtitleFont { get; set; } = "Tahoma";
    public int SubtitleSize { get; set; } = 22;
    public long SubtitleDelayMs { get; set; } = 0;
    public long AudioDelayMs { get; set; } = 0;
    public int DefaultVolume { get; set; } = 100;
    public bool ShowStatsOverlay { get; set; } = true;
    public bool AutoPlayNext { get; set; } = true;
    public bool ShufflePlaylist { get; set; } = false;
    public LoopMode Loop { get; set; } = LoopMode.Off;
    public string AspectRatio { get; set; } = "Auto";
    public string CropGeometry { get; set; } = "Default";
    public bool AlwaysOnTop { get; set; } = false;
}

public class BookmarkItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string MediaPath { get; set; } = "";
    public string Title { get; set; } = "";
    public long PositionMs { get; set; }
    public string Timecode => TimeSpan.FromMilliseconds(PositionMs).ToString(@"hh\:mm\:ss");
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class HistoryItem
{
    public string MediaPath { get; set; } = "";
    public string Title { get; set; } = "";
    public long LastPositionMs { get; set; }
    public long DurationMs { get; set; }
    public DateTime LastPlayed { get; set; } = DateTime.Now;
    public string DisplayTime => TimeSpan.FromMilliseconds(LastPositionMs).ToString(@"hh\:mm\:ss");
}

public class PlaylistItem
{
    public string Title { get; set; } = "";
    public string UrlOrPath { get; set; } = "";
    public override string ToString() => string.IsNullOrWhiteSpace(Title) ? UrlOrPath : Title;
}

public class PlayerDataStore
{
    public AppSettings Settings { get; set; } = new();
    public List<BookmarkItem> Bookmarks { get; set; } = new();
    public List<HistoryItem> History { get; set; } = new();
    public List<PlaylistItem> Playlist { get; set; } = new();
}
