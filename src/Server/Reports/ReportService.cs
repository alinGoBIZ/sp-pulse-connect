using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Monitorizare.Server.Reports;

public record AppTime(string App, TimeSpan Time);

public record DaySummary(
    int EmployeeId,
    string EmployeeName,
    DateOnly Day,
    TimeSpan Active,
    TimeSpan Idle,
    TimeSpan Productive,
    double Score,
    IReadOnlyList<AppTime> TopApps);

public class ReportService(AppDb db)
{
    public static readonly TimeZoneInfo RomaniaTz = FindRomaniaTz();

    private static TimeZoneInfo FindRomaniaTz()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Bucharest"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("GTB Standard Time"); }
    }

    public static DateTime DayStartUtc(DateOnly dayRo) =>
        TimeZoneInfo.ConvertTimeToUtc(dayRo.ToDateTime(TimeOnly.MinValue), RomaniaTz);

    public static DateTime ToRomania(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, RomaniaTz);

    /// <summary>Rezumatul zilei pentru toți angajații.</summary>
    public async Task<IReadOnlyList<DaySummary>> GetDayAsync(DateOnly dayRo)
    {
        var employees = await db.Employees.OrderBy(e => e.Name).ToListAsync();
        var sessions = await LoadSessionsAsync(null, dayRo, dayRo);
        var classifier = new AppClassifier(await db.Categories.OrderBy(c => c.Id).ToListAsync());
        return employees
            .Select(e => Summarize(e, dayRo, sessions.Where(s => s.EmployeeId == e.Id), classifier))
            .ToList();
    }

    /// <summary>Un rezumat pe zi, pentru fiecare zi din interval (inclusiv capetele).</summary>
    public async Task<IReadOnlyList<DaySummary>> GetRangeAsync(int employeeId, DateOnly fromRo, DateOnly toRo)
    {
        var emp = await db.Employees.SingleAsync(e => e.Id == employeeId);
        var sessions = await LoadSessionsAsync(employeeId, fromRo, toRo);
        var classifier = new AppClassifier(await db.Categories.OrderBy(c => c.Id).ToListAsync());
        var result = new List<DaySummary>();
        for (var d = fromRo; d <= toRo; d = d.AddDays(1))
            result.Add(Summarize(emp, d, sessions, classifier));
        return result;
    }

    /// <summary>Sesiunile unui angajat într-o zi, tăiate la granițele zilei (ora RO). Folosit pentru graficul zilei.</summary>
    public async Task<IReadOnlyList<ActivitySession>> GetSessionsAsync(int employeeId, DateOnly dayRo) =>
        (await LoadSessionsAsync(employeeId, dayRo, dayRo)).OrderBy(s => s.StartUtc).ToList();

    private async Task<List<ActivitySession>> LoadSessionsAsync(int? employeeId, DateOnly fromRo, DateOnly toRo)
    {
        var start = DayStartUtc(fromRo);
        var end = DayStartUtc(toRo.AddDays(1));
        var q = db.Sessions.AsNoTracking().Where(s => s.StartUtc < end && s.EndUtc > start);
        if (employeeId is int id) q = q.Where(s => s.EmployeeId == id);
        return await q.ToListAsync();
    }

    private static DaySummary Summarize(Employee emp, DateOnly dayRo, IEnumerable<ActivitySession> sessions, AppClassifier classifier)
    {
        var dayStart = DayStartUtc(dayRo);
        var dayEnd = DayStartUtc(dayRo.AddDays(1));
        TimeSpan active = TimeSpan.Zero, idle = TimeSpan.Zero, productive = TimeSpan.Zero;
        var perApp = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in sessions)
        {
            var from = s.StartUtc > dayStart ? s.StartUtc : dayStart;
            var to = s.EndUtc < dayEnd ? s.EndUtc : dayEnd;
            if (to <= from) continue;
            var len = to - from;

            if (s.IsIdle) { idle += len; continue; }
            active += len;
            if (classifier.Classify(s.ProcessName, s.WindowTitle) == Category.Productive) productive += len;
            perApp[s.ProcessName] = perApp.GetValueOrDefault(s.ProcessName) + len;
        }

        var score = active > TimeSpan.Zero ? productive / active : 0;
        var top = perApp.OrderByDescending(kv => kv.Value).Take(10).Select(kv => new AppTime(kv.Key, kv.Value)).ToList();
        return new DaySummary(emp.Id, emp.Name, dayRo, active, idle, productive, score, top);
    }
}
