using System.IO;
using AliPlayer.Models;
using LibVLCSharp.Shared;

namespace AliPlayer.Services;

public record TrackInfo(int Id, string Name)
{
    public override string ToString() => Name;
}

public class PlayerService : IDisposable
{
    public LibVLC LibVlc { get; private set; }
    public MediaPlayer PrimaryPlayer { get; private set; }
    public MediaPlayer SecondaryPlayer { get; private set; }
    public Equalizer Equalizer { get; private set; }

    public string CurrentPath { get; private set; } = "";
    public string SecondaryPath { get; private set; } = "";

    public long? RepeatA { get; set; }
    public long? RepeatB { get; set; }

    public event Action? PrimaryEnded;

    public PlayerService(AppSettings settings)
    {
        LibVlc = CreateLibVlc(settings);
        PrimaryPlayer = new MediaPlayer(LibVlc);
        SecondaryPlayer = new MediaPlayer(LibVlc);
        Equalizer = new Equalizer();
        PrimaryPlayer.SetEqualizer(Equalizer);
        PrimaryPlayer.EndReached += (_, _) => PrimaryEnded?.Invoke();
    }

    private static LibVLC CreateLibVlc(AppSettings settings)
    {
        var opts = new List<string>
        {
            "--no-video-title-show",
            $"--network-caching={Math.Clamp(settings.NetworkCachingMs, 200, 10000)}",
            "--file-caching=1000",
            "--live-caching=1000",
            "--drop-late-frames",
            "--skip-frames",
            $"--freetype-font={settings.SubtitleFont}",
            $"--freetype-rel-fontsize={Math.Clamp(30 - settings.SubtitleSize / 2, 10, 26)}",
            "--sub-text-scale=100",
            "--subsdec-encoding=UTF-8",
            "--bidi-support"
        };

        switch (settings.Decoder)
        {
            case DecoderMode.HWPlus:
                opts.Add("--avcodec-hw=d3d11va");
                opts.Add("--avcodec-fast");
                break;
            case DecoderMode.HW:
                opts.Add("--avcodec-hw=any");
                break;
            case DecoderMode.SW:
                opts.Add("--avcodec-hw=none");
                break;
        }

        return new LibVLC(opts.ToArray());
    }

    public void Reinitialize(AppSettings settings)
    {
        var oldPath = CurrentPath;
        var oldPos = PrimaryPlayer.Time;
        var wasPlaying = PrimaryPlayer.IsPlaying;
        var oldRatio = PrimaryPlayer.AspectRatio;
        var oldCrop = PrimaryPlayer.CropGeometry;

        PrimaryPlayer.Stop();
        SecondaryPlayer.Stop();
        PrimaryPlayer.Dispose();
        SecondaryPlayer.Dispose();
        LibVlc.Dispose();

        LibVlc = CreateLibVlc(settings);
        PrimaryPlayer = new MediaPlayer(LibVlc);
        SecondaryPlayer = new MediaPlayer(LibVlc);
        PrimaryPlayer.SetEqualizer(Equalizer);
        PrimaryPlayer.AspectRatio = oldRatio;
        PrimaryPlayer.CropGeometry = oldCrop;
        PrimaryPlayer.EndReached += (_, _) => PrimaryEnded?.Invoke();

        if (!string.IsNullOrEmpty(oldPath))
        {
            LoadMedia(oldPath, PrimaryPlayer, isSecondary: false, settings);
            if (oldPos > 0) PrimaryPlayer.Time = oldPos;
            if (!wasPlaying) PrimaryPlayer.Pause();
        }
    }

    public void LoadMedia(string pathOrUrl, MediaPlayer player, bool isSecondary, AppSettings settings)
    {
        bool isNetwork = pathOrUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         pathOrUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                         pathOrUrl.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase) ||
                         pathOrUrl.StartsWith("rtmp://", StringComparison.OrdinalIgnoreCase);

        using var media = isNetwork
            ? new Media(LibVlc, new Uri(pathOrUrl))
            : new Media(LibVlc, pathOrUrl, FromType.FromPath);

        if (settings.Decoder == DecoderMode.HWPlus)
            media.AddOption(":avcodec-hw=d3d11va");
        else if (settings.Decoder == DecoderMode.HW)
            media.AddOption(":avcodec-hw=any");
        else
            media.AddOption(":avcodec-hw=none");

        media.AddOption($":network-caching={Math.Clamp(settings.NetworkCachingMs, 200, 10000)}");

        if (isSecondary)
            SecondaryPath = pathOrUrl;
        else
            CurrentPath = pathOrUrl;

        player.Play(media);
    }

    public List<TrackInfo> GetAudioTracks()
    {
        var list = new List<TrackInfo>();
        foreach (var t in PrimaryPlayer.AudioTrackDescription)
            list.Add(new TrackInfo(t.Id, string.IsNullOrWhiteSpace(t.Name) ? $"Track {t.Id}" : t.Name));
        return list;
    }

    public List<TrackInfo> GetSubtitleTracks()
    {
        var list = new List<TrackInfo>();
        foreach (var t in PrimaryPlayer.SpuDescription)
            list.Add(new TrackInfo(t.Id, string.IsNullOrWhiteSpace(t.Name) ? $"Sub {t.Id}" : t.Name));
        return list;
    }

    public void SetAudioTrack(int id) => PrimaryPlayer.SetAudioTrack(id);
    public void SetSubtitleTrack(int id) => PrimaryPlayer.SetSpu(id);

    public void SetAspectRatio(string ratio)
    {
        PrimaryPlayer.AspectRatio = ratio == "Auto" ? null : ratio;
    }

    public void SetCropGeometry(string crop)
    {
        PrimaryPlayer.CropGeometry = crop == "Default" ? null : crop;
    }

    public bool LoadSubtitle(string subtitlePath)
    {
        if (!File.Exists(subtitlePath)) return false;
        return PrimaryPlayer.AddSlave(MediaSlaveType.Subtitle, new Uri(subtitlePath).AbsoluteUri, true);
    }

    public void SetSubtitleDelayMs(long delayMs) => PrimaryPlayer.SetSpuDelay(delayMs * 1000);
    public void SetAudioDelayMs(long delayMs) => PrimaryPlayer.SetAudioDelay(delayMs * 1000);

    public void ApplyVideoAdjustments(bool enable, float brightness, float contrast, float saturation, float hue, float gamma)
    {
        PrimaryPlayer.SetAdjustInt(VideoAdjustOption.Enable, enable ? 1 : 0);
        if (!enable) return;
        PrimaryPlayer.SetAdjustFloat(VideoAdjustOption.Brightness, brightness);
        PrimaryPlayer.SetAdjustFloat(VideoAdjustOption.Contrast, contrast);
        PrimaryPlayer.SetAdjustFloat(VideoAdjustOption.Saturation, saturation);
        PrimaryPlayer.SetAdjustFloat(VideoAdjustOption.Hue, hue);
        PrimaryPlayer.SetAdjustFloat(VideoAdjustOption.Gamma, gamma);
    }

    public void NextChapter()
    {
        if (PrimaryPlayer.ChapterCount > 0) PrimaryPlayer.NextChapter();
    }

    public void PreviousChapter()
    {
        if (PrimaryPlayer.ChapterCount > 0) PrimaryPlayer.PreviousChapter();
    }

    public (int current, int total) GetChapterInfo()
    {
        return (PrimaryPlayer.Chapter, PrimaryPlayer.ChapterCount);
    }

    public void ApplyEqualizer(float preampDb, float[] bandGains)
    {
        Equalizer.SetPreamp(preampDb);
        uint count = Equalizer.BandCount;
        for (uint i = 0; i < count && i < bandGains.Length; i++)
        {
            Equalizer.SetAmp(bandGains[i], i);
        }
        PrimaryPlayer.SetEqualizer(Equalizer);
    }

    public string TakeScreenshot()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "AliPlayer");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"AliPlayer_{DateTime.Now:yyyyMMdd_HHmmss}.png");
        PrimaryPlayer.TakeSnapshot(0, file, 0, 0);
        return file;
    }

    public (float fps, int dropped, int decoded, float bitrateMbps, string resolution) GetStats()
    {
        var media = PrimaryPlayer.Media;
        if (media == null)
            return (0, 0, 0, 0, "-");

        var stats = media.Statistics;
        uint w = 0, h = 0;
        PrimaryPlayer.Size(0, ref w, ref h);
        var res = (w > 0 && h > 0) ? $"{w}x{h}" : "-";
        float bitrateMbps = stats.InputBitrate * 8f / 1_000_000f;
        return (PrimaryPlayer.Fps, stats.LostPictures, stats.DecodedVideo, bitrateMbps, res);
    }

    public void Dispose()
    {
        PrimaryPlayer.Stop();
        SecondaryPlayer.Stop();
        Equalizer.Dispose();
        PrimaryPlayer.Dispose();
        SecondaryPlayer.Dispose();
        LibVlc.Dispose();
    }
}
