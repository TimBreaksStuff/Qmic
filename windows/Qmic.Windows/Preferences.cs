using System.Text.Json;
using System.Text.Json.Serialization;
using Qmic.Audio;

namespace Qmic;

/// Everything persisted: one ordered array of endpoint ids per direction, the
/// ignore set, a name cache so disconnected devices still have a label, and the
/// two timing knobs. Stored as JSON next to the other per-user app data.
sealed class Preferences
{
    public List<string> OutputPriority { get; set; } = [];
    public List<string> InputPriority { get; set; } = [];
    public HashSet<string> Ignored { get; set; } = [];
    public Dictionary<string, string> Names { get; set; } = [];
    public int SettleDelayMs { get; set; } = 400;
    public int ReverifyDelayMs { get; set; } = 1500;
    public bool Seeded { get; set; }

    [JsonIgnore]
    public static string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Qmic", "settings.json");

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Preferences Load()
    {
        if (!File.Exists(Path)) return new Preferences();
        return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path)) ?? new Preferences();
    }

    public void Save()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(this, Options));
    }

    public List<string> Priority(Direction direction) =>
        direction == Direction.Output ? OutputPriority : InputPriority;

    public void SetPriority(Direction direction, List<string> ids)
    {
        if (direction == Direction.Output) OutputPriority = ids; else InputPriority = ids;
        Save();
    }

    public string Name(string id) => Names.TryGetValue(id, out var name) ? name : id;

    public bool IsIgnored(string id) => Ignored.Contains(id);

    public void SetIgnored(string id, bool value)
    {
        if (value) Ignored.Add(id); else Ignored.Remove(id);
        Save();
    }
}
