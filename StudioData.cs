using Godot;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

public record StudioData(int Version = 1, bool Low = false, int Width = 1360, int Height = 864)
{
    private static string FileAt(string name)
    {
        #if DEBUG
        if (TestDirectory != null) return Path.Combine(TestDirectory,name);
        #endif
        return ProjectSettings.GlobalizePath("user://" + name);
    }
    #if DEBUG
    internal static string? TestDirectory { get; set; }
    #endif

    public static StudioData Read(out bool recovered)
    {
        recovered = false;
        foreach (string name in new[] { "settings.json", "settings.bak" })
        {
            if (!File.Exists(FileAt(name))) continue;
            try
            {
                var settings = JsonSerializer.Deserialize<StudioData>(File.ReadAllText(FileAt(name)));
                if (settings is { Version: 1, Width: >= 900 and <= 10000, Height: >= 600 and <= 8000 })
                    return settings;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
            recovered = true;
        }
        return new StudioData();
    }

    public void Save()
    {
        string path = FileAt("settings.json");
        string temp = FileAt("settings." + System.Environment.ProcessId + ".tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            if (File.Exists(path))
            {
                _ = Read(out bool damaged);
                File.Replace(temp,path,damaged ? null : FileAt("settings.bak"));
            }
            else File.Move(temp,path);
        }
        finally { File.Delete(temp); }
    }

    private static string LogPath => FileAt("diagnostics.log");
    public static void Log(string code)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-7);
            var log = File.Exists(LogPath) && new FileInfo(LogPath).Length<=10*1024*1024
                ? File.ReadAllLines(LogPath) : Array.Empty<string>();
            var lines = log.Where(s => s.Length <= 100 && DateTime.TryParse(s.Split('|')[0],out var date)
                && date.ToUniversalTime() >= cutoff).TakeLast(1999);
            if (code != "") lines = lines.Append($"{DateTime.UtcNow:O}|0.3.0|{code}");
            File.WriteAllLines(LogPath,lines);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
    public static void Export(string path)
    {
        Log("");
        var allowed = File.ReadAllLines(LogPath).Where(line =>
            System.Text.RegularExpressions.Regex.IsMatch(line, @"^[0-9.:TZ-]+\|0\.[123]\.0\|(CATALOG|BASE_LOAD|OUTFIT_LOAD)$"));
        File.WriteAllLines(path,allowed.ToArray());
    }
    public static void Clear()
    {
        foreach (string name in new[] { "settings.json", "settings.bak", "diagnostics.log" })
            File.Delete(FileAt(name));
    }
}
