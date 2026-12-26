using System.IO;
using System.Text.Json;
using AliPlayer.Models;

namespace AliPlayer.Services;

public class StorageService
{
    private readonly string _dirPath;
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public PlayerDataStore Data { get; private set; } = new();

    public StorageService()
    {
        _dirPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AliPlayer");
        _filePath = Path.Combine(_dirPath, "data.json");
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                Data = JsonSerializer.Deserialize<PlayerDataStore>(json) ?? new PlayerDataStore();
            }
        }
        catch
        {
            Data = new PlayerDataStore();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(_dirPath);
            var json = JsonSerializer.Serialize(Data, _jsonOptions);
            File.WriteAllText(_filePath, json);
        }
        catch
        {
            // Silently ignore IO errors on exit
        }
    }

    public void AddOrUpdateHistory(string path, long posMs, long durationMs)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        var existing = Data.History.FirstOrDefault(h =>
            string.Equals(h.MediaPath, path, StringComparison.OrdinalIgnoreCase));

        var title = path.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("rtsp", StringComparison.OrdinalIgnoreCase)
            ? path
            : Path.GetFileName(path);

        if (existing != null)
        {
            existing.LastPositionMs = posMs;
            existing.DurationMs = durationMs;
            existing.LastPlayed = DateTime.Now;
            Data.History.Remove(existing);
            Data.History.Insert(0, existing);
        }
        else
        {
            Data.History.Insert(0, new HistoryItem
            {
                MediaPath = path,
                Title = title,
                LastPositionMs = posMs,
                DurationMs = durationMs,
                LastPlayed = DateTime.Now
            });
        }

        if (Data.History.Count > 50)
            Data.History = Data.History.Take(50).ToList();

        Save();
    }

    public List<PlaylistItem> ParseM3U(string filePath)
    {
        var items = new List<PlaylistItem>();
        if (!File.Exists(filePath)) return items;

        var lines = File.ReadAllLines(filePath);
        string? pendingTitle = null;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                var commaIdx = line.IndexOf(',');
                pendingTitle = commaIdx >= 0 && commaIdx + 1 < line.Length
                    ? line[(commaIdx + 1)..].Trim()
                    : null;
            }
            else if (!line.StartsWith('#'))
            {
                var title = pendingTitle ?? (line.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? line
                    : Path.GetFileName(line));
                items.Add(new PlaylistItem { Title = title, UrlOrPath = line });
                pendingTitle = null;
            }
        }

        return items;
    }
}
