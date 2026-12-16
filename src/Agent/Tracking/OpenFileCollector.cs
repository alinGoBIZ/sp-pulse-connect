using Monitorizare.Shared;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Reține numele documentelor deschise, preluate din titlul ferestrei active (prin <see cref="FileExtractor"/>).
/// Un document se reține o singură dată când devine fereastra activă (nu la fiecare sondaj).
/// </summary>
public sealed class OpenFileCollector
{
    private readonly List<OpenFileDto> _pending = new();
    private string? _last;

    public void Observe(string processName, string windowTitle, DateTime nowUtc)
    {
        var path = FileExtractor.PathFromTitle(processName, windowTitle);
        if (path is null) { _last = null; return; }
        if (path == _last) return; // aceeași fereastră activă încă
        _last = path;
        _pending.Add(new OpenFileDto(Guid.NewGuid(), path, nowUtc));
    }

    /// <summary>Documentele adunate (fără a le șterge — se șterg după confirmarea serverului).</summary>
    public IReadOnlyList<OpenFileDto> Pending() => _pending.ToList();

    public void Remove(IEnumerable<Guid> ids)
    {
        var set = ids.ToHashSet();
        _pending.RemoveAll(f => set.Contains(f.ClientId));
    }
}
