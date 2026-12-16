using System.Text.Json;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Upload;

/// <summary>Coadă pe disc: sesiunile rămân aici până când serverul confirmă primirea (supraviețuiesc repornirii).</summary>
public sealed class OfflineQueue
{
    private readonly string _path;
    private readonly object _lock = new();
    private List<ActivityDto> _items;

    public OfflineQueue(string path)
    {
        _path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _items = Load();
    }

    public int Count { get { lock (_lock) return _items.Count; } }

    public void Enqueue(IEnumerable<ActivityDto> items)
    {
        lock (_lock)
        {
            var before = _items.Count;
            _items.AddRange(items);
            if (_items.Count != before) Save();
        }
    }

    public IReadOnlyList<ActivityDto> Peek(int max)
    {
        lock (_lock) return _items.Take(max).ToList();
    }

    public void Clear()
    {
        lock (_lock) { _items.Clear(); if (File.Exists(_path)) File.Delete(_path); }
    }

    public void Remove(IEnumerable<Guid> ids)
    {
        var set = ids.ToHashSet();
        lock (_lock)
        {
            if (_items.RemoveAll(i => set.Contains(i.ClientSessionId)) > 0) Save();
        }
    }

    private List<ActivityDto> Load()
    {
        if (!File.Exists(_path)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<ActivityDto>>(File.ReadAllText(_path)) ?? new();
        }
        catch (JsonException)
        {
            // Nu păstrăm copii corupte ale datelor personale.
            File.Delete(_path);
            return new();
        }
    }

    private void Save()
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_items));
        if (File.Exists(_path)) File.Replace(tmp, _path, null);
        else File.Move(tmp, _path);
    }
}

