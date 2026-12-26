using System.Text.Json;
namespace ZabbixMonitor;
public static class AlarmPreferences
{
    private static readonly object Gate = new();
    private static readonly string FilePath = Path.Combine(Directory.GetCurrentDirectory(), "alarm-preferences.json");
    private static HashSet<string>? muted;
    private static HashSet<string> Load()
    {
        if (muted != null) return muted;
        muted = File.Exists(FilePath)
            ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(FilePath))
                ?? throw new InvalidDataException("Invalid alarm preferences.")
            : new HashSet<string>();
        return muted;
    }
    public static bool IsEnabled(string triggerId)
    {
        lock (Gate) return !Load().Contains(triggerId);
    }
    public static void SetEnabled(string triggerId, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(triggerId)) throw new ArgumentException("Missing trigger ID.");
        lock (Gate)
        {
            var next = new HashSet<string>(Load());
            if (enabled) next.Remove(triggerId); else next.Add(triggerId);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(next));
            File.Move(temp, FilePath, true);
            muted = next;
        }
    }
}
