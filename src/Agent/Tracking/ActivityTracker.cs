using Monitorizare.Shared;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Transformă observațiile periodice (la 5 s) în sesiuni: aceeași fereastră se prelungește,
/// o fereastră nouă închide sesiunea, iar inactivitatea peste prag devine o sesiune „inactiv”
/// care începe din momentul ultimei atingeri a mouse-ului/tastaturii.
/// </summary>
public sealed class ActivityTracker(IWindowProbe probe, TimeSpan idleThreshold)
{
    private sealed class Open
    {
        public Guid Id = Guid.NewGuid();
        public required string Process;
        public required string Title;
        public required bool IsIdle;
        public required DateTime Start;
    }

    private readonly List<ActivityDto> _closed = new();
    private readonly object _lock = new();
    private Open? _current;

    public TimeSpan IdleThreshold { get; set; } = idleThreshold;

    public void Tick(DateTime nowUtc)
    {
        var idle = probe.GetIdleTime();
        lock (_lock)
        {
            if (idle >= IdleThreshold)
            {
                if (_current is { IsIdle: true }) return;
                var lastInput = nowUtc - idle;
                var start = _current is null ? nowUtc : (lastInput > _current.Start ? lastInput : _current.Start);
                Close(start);
                _current = new Open { Process = "", Title = "", IsIdle = true, Start = start };
                return;
            }

            var (process, title) = probe.GetForeground();
            if (_current is { IsIdle: false } c && c.Process == process && c.Title == title) return;

            Close(nowUtc);
            _current = new Open { Process = process, Title = title, IsIdle = false, Start = nowUtc };
        }
    }

    /// <summary>Doar sesiunile deja închise.</summary>
    public IReadOnlyList<ActivityDto> DrainClosed()
    {
        lock (_lock)
        {
            var result = _closed.ToList();
            _closed.Clear();
            return result;
        }
    }

    /// <summary>
    /// Sesiunile închise plus bucata din sesiunea curentă până la <paramref name="nowUtc"/>,
    /// ca să ajungă la server și ce face cineva de 3 ore în aceeași fereastră.
    /// Sesiunea curentă continuă cu un identificator nou.
    /// </summary>
    public IReadOnlyList<ActivityDto> Drain(DateTime nowUtc)
    {
        lock (_lock)
        {
            if (_current is { } c && nowUtc > c.Start)
            {
                Close(nowUtc);
                _current = new Open { Process = c.Process, Title = c.Title, IsIdle = c.IsIdle, Start = nowUtc };
            }
            var result = _closed.ToList();
            _closed.Clear();
            return result;
        }
    }

    public void Reset()
    {
        lock (_lock) { _current = null; _closed.Clear(); }
    }

    private void Close(DateTime endUtc)
    {
        if (_current is null) return;
        if (endUtc > _current.Start)
            // Titlul ferestrei nu părăsește dispozitivul: serverul oricum nu îl stochează.
            _closed.Add(new ActivityDto(_current.Id, _current.Process, "", _current.Start, endUtc, _current.IsIdle));
        _current = null;
    }
}

