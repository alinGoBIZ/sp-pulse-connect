using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Monitorizare.Server.Reports;

public record AppTime(string App, TimeSpan Time, Category Category);

public record DaySummary(
    int EmployeeId,
    string EmployeeName,
    DateOnly Day,
    TimeSpan Active,
    TimeSpan Idle,
    TimeSpan Productive,
    double Score,
    IReadOnlyList<AppTime> TopApps);

public record TimelineSegment(DateTime StartRo, DateTime EndRo, Category Category, bool IsIdle, string App);
public record HeatCell(DayOfWeek Day, int Hour, TimeSpan Active);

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
        var sched = await LoadScheduleAsync();
        return employees
            .Select(e => Summarize(e, dayRo, sessions.Where(s => s.EmployeeId == e.Id), classifier, sched))
            .ToList();
    }

    /// <summary>Programul de lucru global; lipsă → implicit non-stop, toate zilele.</summary>
    private async Task<WorkSchedule> LoadScheduleAsync() =>
        await db.WorkSchedules.AsNoTracking().OrderBy(w => w.Id).FirstOrDefaultAsync() ?? new WorkSchedule();

    /// <summary>Taie intervalul [from,to] (UTC) la fereastra de program a zilei RO. Întoarce interval gol dacă ziua nu e lucrătoare sau nu există suprapunere.</summary>
    public static (DateTime From, DateTime To) ClampToSchedule(DateTime fromUtc, DateTime toUtc, DateOnly dayRo, WorkSchedule sched)
    {
        if (!sched.IsWorkDay(dayRo.DayOfWeek)) return (fromUtc, fromUtc);
        var dayStart = DayStartUtc(dayRo);
        var winStart = dayStart + sched.StartLocal.ToTimeSpan();
        var winEnd = sched.CountsWholeDay ? DayStartUtc(dayRo.AddDays(1)) : dayStart + sched.EndLocal.ToTimeSpan();
        var a = fromUtc > winStart ? fromUtc : winStart;
        var b = toUtc < winEnd ? toUtc : winEnd;
        return b > a ? (a, b) : (fromUtc, fromUtc);
    }

    /// <summary>Un rezumat pe zi, pentru fiecare zi din interval (inclusiv capetele).</summary>
    public async Task<IReadOnlyList<DaySummary>> GetRangeAsync(int employeeId, DateOnly fromRo, DateOnly toRo)
    {
        var emp = await db.Employees.SingleAsync(e => e.Id == employeeId);
        var sessions = await LoadSessionsAsync(employeeId, fromRo, toRo);
        var classifier = new AppClassifier(await db.Categories.OrderBy(c => c.Id).ToListAsync());
        var sched = await LoadScheduleAsync();
        var result = new List<DaySummary>();
        for (var d = fromRo; d <= toRo; d = d.AddDays(1))
            result.Add(Summarize(emp, d, sessions, classifier, sched));
        return result;
    }

    /// <summary>Sesiunile unui angajat într-o zi, tăiate la granițele zilei (ora RO). Folosit pentru graficul zilei.</summary>
    public async Task<IReadOnlyList<ActivitySession>> GetSessionsAsync(int employeeId, DateOnly dayRo) =>
        (await LoadSessionsAsync(employeeId, dayRo, dayRo)).OrderBy(s => s.StartUtc).ToList();

    /// <summary>Segmentele zilei pentru bara colorată și cronologie (sesiunile tăiate la granițele zilei).</summary>
    public async Task<IReadOnlyList<TimelineSegment>> GetDayTimelineAsync(int employeeId, DateOnly dayRo)
    {
        var sessions = await GetSessionsAsync(employeeId, dayRo);
        var classifier = new AppClassifier(await db.Categories.OrderBy(c => c.Id).ToListAsync());
        var dayStart = DayStartUtc(dayRo);
        var dayEnd = DayStartUtc(dayRo.AddDays(1));
        var result = new List<TimelineSegment>();
        foreach (var s in sessions)
        {
            var from = s.StartUtc > dayStart ? s.StartUtc : dayStart;
            var to = s.EndUtc < dayEnd ? s.EndUtc : dayEnd;
            if (to <= from) continue;
            var cat = s.IsIdle ? Category.Neutral : classifier.Classify(s.ProcessName, s.WindowTitle);
            result.Add(new TimelineSegment(ToRomania(from), ToRomania(to), cat, s.IsIdle, AppLabel(s.ProcessName, s.WindowTitle)));
        }
        return result;
    }

    /// <summary>Activitatea (fără inactivitate) pe zi-din-săptămână × oră, în ora României. Pentru harta pe ore.</summary>
    public async Task<IReadOnlyList<HeatCell>> GetHourHeatmapAsync(int employeeId, DateOnly fromRo, DateOnly toRo)
    {
        var start = DayStartUtc(fromRo);
        var end = DayStartUtc(toRo.AddDays(1));
        var sessions = await LoadSessionsAsync(employeeId, fromRo, toRo);
        var map = new Dictionary<(DayOfWeek, int), TimeSpan>();
        foreach (var s in sessions)
        {
            if (s.IsIdle) continue;
            var a = s.StartUtc > start ? s.StartUtc : start;
            var b = s.EndUtc < end ? s.EndUtc : end;
            var ro = ToRomania(a);
            var roEnd = ToRomania(b);
            while (ro < roEnd)
            {
                var hourEnd = ro.Date.AddHours(ro.Hour + 1);
                var segEnd = hourEnd < roEnd ? hourEnd : roEnd;
                var key = (ro.DayOfWeek, ro.Hour);
                map[key] = map.GetValueOrDefault(key) + (segEnd - ro);
                ro = segEnd;
            }
        }
        return map.Select(kv => new HeatCell(kv.Key.Item1, kv.Key.Item2, kv.Value))
            .OrderBy(c => c.Day).ThenBy(c => c.Hour).ToList();
    }

    private async Task<List<ActivitySession>> LoadSessionsAsync(int? employeeId, DateOnly fromRo, DateOnly toRo)
    {
        var start = DayStartUtc(fromRo);
        var end = DayStartUtc(toRo.AddDays(1));
        var q = db.Sessions.AsNoTracking().Where(s => s.StartUtc < end && s.EndUtc > start);
        if (employeeId is int id) q = q.Where(s => s.EmployeeId == id);
        return await q.ToListAsync();
    }

    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "firefox", "opera", "brave", "vivaldi" };

    /// <summary>
    /// Eticheta din rapoarte: numele procesului, iar pentru browsere site-ul/pagina
    /// (primul segment din „Pagină - Site - Google Chrome”) cu numele browserului.
    /// </summary>
    public static string AppLabel(string processName, string windowTitle)
    {
        if (!Browsers.Contains(processName)) return processName;
        var first = windowTitle.Split(" - ", 2)[0].Trim();
        return first.Length == 0 ? processName : $"{first} ({processName})";
    }

    private static DaySummary Summarize(Employee emp, DateOnly dayRo, IEnumerable<ActivitySession> sessions, AppClassifier classifier, WorkSchedule sched)
    {
        var dayStart = DayStartUtc(dayRo);
        var dayEnd = DayStartUtc(dayRo.AddDays(1));
        TimeSpan active = TimeSpan.Zero, idle = TimeSpan.Zero, productive = TimeSpan.Zero;
        var perApp = new Dictionary<string, (TimeSpan Time, Category Cat)>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in sessions)
        {
            var from = s.StartUtc > dayStart ? s.StartUtc : dayStart;
            var to = s.EndUtc < dayEnd ? s.EndUtc : dayEnd;
            (from, to) = ClampToSchedule(from, to, dayRo, sched); // doar timpul din program
            if (to <= from) continue;
            var len = to - from;

            if (s.IsIdle) { idle += len; continue; }
            active += len;
            var cat = classifier.Classify(s.ProcessName, s.WindowTitle);
            if (cat == Category.Productive) productive += len;
            var label = AppLabel(s.ProcessName, s.WindowTitle);
            perApp[label] = (perApp.GetValueOrDefault(label).Time + len, cat);
        }

        var score = active > TimeSpan.Zero ? productive / active : 0;
        var top = perApp.OrderByDescending(kv => kv.Value.Time).Take(10)
            .Select(kv => new AppTime(kv.Key, kv.Value.Time, kv.Value.Cat)).ToList();
        return new DaySummary(emp.Id, emp.Name, dayRo, active, idle, productive, score, top);
    }
}
