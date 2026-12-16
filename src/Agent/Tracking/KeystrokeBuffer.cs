using System.Text;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Grupează tastele pe fereastra activă. Când fereastra se schimbă, închide segmentul curent.
/// Dacă procesul e în lista de excepții (manageri de parole) sau titlul pare bancar/parolă,
/// segmentul e <b>suprimat</b> — nu pleacă niciodată de pe calculatorul angajatului.
/// </summary>
public sealed class KeystrokeBuffer
{
    private readonly Func<(string Proc, string Title)> _window;
    private readonly IReadOnlyList<string> _excluded;
    private readonly List<KeystrokeDto> _segments = new();
    private readonly StringBuilder _text = new();
    private (string Proc, string Title)? _cur;
    private DateTime _start, _end;

    public KeystrokeBuffer(Func<(string Proc, string Title)> window, IReadOnlyList<string> excludedProcesses)
    {
        _window = window;
        _excluded = excludedProcesses;
    }

    public void Append(char c, DateTime nowUtc)
    {
        var win = _window();
        if (_cur is null || !win.Equals(_cur.Value))
        {
            FlushSegment();
            _cur = win;
            _start = nowUtc;
        }
        _text.Append(c);
        _end = nowUtc;
    }

    public IReadOnlyList<KeystrokeDto> Drain()
    {
        FlushSegment();
        _cur = null;
        var r = _segments.ToList();
        _segments.Clear();
        return r;
    }

    private void FlushSegment()
    {
        if (_cur is null || _text.Length == 0) { _text.Clear(); return; }
        var win = _cur.Value;
        if (!IsSuppressed(win))
            _segments.Add(new KeystrokeDto(Guid.NewGuid(), win.Proc, win.Title, _text.ToString(), _start, _end));
        _text.Clear();
    }

    private bool IsSuppressed((string Proc, string Title) win)
    {
        if (_excluded.Any(e => win.Proc.Contains(e, StringComparison.OrdinalIgnoreCase))) return true;
        var t = (win.Title ?? "").ToLowerInvariant();
        return t.Contains("banc") || t.Contains("bank") || t.Contains("parol") || t.Contains("password");
    }
}
