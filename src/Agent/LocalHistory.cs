using System.Text.Json;
using Monitorizare.Shared;

namespace Monitorizare.Agent;

/// <summary>
/// Copie locală a ce s-a trimis azi, ca angajatul să poată vedea exact ce date au plecat despre el.
/// Un fișier pe zi; fișierele mai vechi de 7 zile se șterg.
/// </summary>
public sealed class LocalHistory(string dir)
{
    private readonly object _lock = new();

    private string FileFor(DateOnly day) => Path.Combine(dir, $"trimis-{day:yyyyMMdd}.json");

    public void Add(IEnumerable<ActivityDto> sent)
    {
        lock (_lock)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var items = Read(today);
            items.AddRange(sent);
            Directory.CreateDirectory(dir);
            File.WriteAllText(FileFor(today), JsonSerializer.Serialize(items));
            Cleanup(today);
        }
    }

    public List<ActivityDto> Today()
    {
        lock (_lock) return Read(DateOnly.FromDateTime(DateTime.Now));
    }

    private List<ActivityDto> Read(DateOnly day)
    {
        var f = FileFor(day);
        if (!File.Exists(f)) return new();
        try { return JsonSerializer.Deserialize<List<ActivityDto>>(File.ReadAllText(f)) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private void Cleanup(DateOnly today)
    {
        foreach (var f in Directory.GetFiles(dir, "trimis-*.json"))
            if (DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(f)["trimis-".Length..], "yyyyMMdd", out var d) && d < today.AddDays(-7))
                File.Delete(f);
    }
}
