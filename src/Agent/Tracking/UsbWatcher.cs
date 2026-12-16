using Monitorizare.Shared;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Observă dispozitivele de stocare amovibile (stick-uri USB) prin diferența între două sondaje.
/// Nu citește conținutul lor — doar litera/eticheta și momentul conectării/deconectării.
/// </summary>
public sealed class UsbWatcher
{
    private HashSet<string> _known;

    public UsbWatcher() => _known = Snapshot();

    /// <summary>Întoarce evenimentele de la ultimul apel (conectări/deconectări).</summary>
    public IReadOnlyList<UsbEventDto> Poll(DateTime nowUtc)
    {
        var current = Snapshot();
        var events = new List<UsbEventDto>();
        foreach (var d in current) if (!_known.Contains(d)) events.Add(new(Guid.NewGuid(), "conectat", d, nowUtc));
        foreach (var d in _known) if (!current.Contains(d)) events.Add(new(Guid.NewGuid(), "deconectat", d, nowUtc));
        _known = current;
        return events;
    }

    private static HashSet<string> Snapshot()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in DriveInfo.GetDrives())
        {
            if (d.DriveType != DriveType.Removable) continue;
            try { if (!d.IsReady) continue; } catch { continue; }
            set.Add($"{d.Name} ({Label(d)})");
        }
        return set;
    }

    private static string Label(DriveInfo d)
    {
        try { return string.IsNullOrWhiteSpace(d.VolumeLabel) ? "fără etichetă" : d.VolumeLabel; }
        catch { return "fără etichetă"; }
    }
}
