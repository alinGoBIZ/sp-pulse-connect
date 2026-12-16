using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Monitorizare.Server.Reports;

public enum LiveState { Active, Idle, Offline }

public record LiveStatus(int EmployeeId, string Name, LiveState State, DateTime? LastSeenUtc);
public record DashboardKpis(int ActiveNow, TimeSpan ActiveToday, double AvgScoreToday, double ScoreDeltaVsLastWeek);
public record TrendPoint(DateOnly Day, double Score);
public record LeaderboardRow(int EmployeeId, string Name, double ScoreToday, IReadOnlyList<double> Last7Scores);

/// <summary>Agregările pentru panoul de ansamblu: stare live, cifrele zilei, tendințe, clasament.</summary>
public class DashboardService(AppDb db, ReportService reports)
{
    public static readonly TimeSpan OfflineAfter = TimeSpan.FromMinutes(2);

    public static LiveState LiveFrom(DateTime? lastSeenUtc, bool lastIsIdle, DateTime nowUtc)
    {
        if (lastSeenUtc is null || nowUtc - lastSeenUtc.Value > OfflineAfter) return LiveState.Offline;
        return lastIsIdle ? LiveState.Idle : LiveState.Active;
    }

    public async Task<IReadOnlyList<LiveStatus>> GetLiveAsync(DateTime nowUtc, int? departmentId = null)
    {
        var emps = await Employees(departmentId).ToListAsync();
        var ids = emps.Select(e => e.Id).ToList();
        // O singură interogare pentru starea idle a ultimei sesiuni a fiecărui angajat (fără N+1).
        var lastIdle = (await db.Sessions
                .Where(s => ids.Contains(s.EmployeeId))
                .GroupBy(s => s.EmployeeId)
                .Select(g => new { Emp = g.Key, IsIdle = g.OrderByDescending(s => s.EndUtc).First().IsIdle })
                .ToListAsync())
            .ToDictionary(x => x.Emp, x => x.IsIdle);
        return emps
            .Select(e => new LiveStatus(e.Id, e.Name, LiveFrom(e.LastSeenUtc, lastIdle.GetValueOrDefault(e.Id), nowUtc), e.LastSeenUtc))
            .ToList();
    }

    public async Task<DashboardKpis> GetKpisAsync(DateTime nowUtc, int? departmentId = null)
    {
        var today = DateOnly.FromDateTime(ReportService.ToRomania(nowUtc));
        var live = await GetLiveAsync(nowUtc, departmentId);
        var activeNow = live.Count(l => l.State == LiveState.Active);

        var ids = (await Employees(departmentId).Select(e => e.Id).ToListAsync()).ToHashSet();
        var todayRows = (await reports.GetDayAsync(today)).Where(r => ids.Contains(r.EmployeeId)).ToList();
        var lastWeekRows = (await reports.GetDayAsync(today.AddDays(-7))).Where(r => ids.Contains(r.EmployeeId)).ToList();

        var activeToday = todayRows.Aggregate(TimeSpan.Zero, (a, r) => a + r.Active);
        var avgToday = AvgScore(todayRows);
        var avgLastWeek = AvgScore(lastWeekRows);
        // Variație relativă față de aceeași zi de acum o săptămână; 0 când nu există referință (fără împărțire la zero).
        var delta = avgLastWeek <= 0 ? 0 : (avgToday - avgLastWeek) / avgLastWeek;

        return new DashboardKpis(activeNow, activeToday, avgToday, delta);
    }

    public async Task<IReadOnlyList<TrendPoint>> GetTeamTrendAsync(DateOnly today, int days, int? departmentId = null)
    {
        var ids = (await Employees(departmentId).Select(e => e.Id).ToListAsync()).ToHashSet();
        var points = new List<TrendPoint>();
        for (var i = days - 1; i >= 0; i--)
        {
            var day = today.AddDays(-i);
            var rows = (await reports.GetDayAsync(day)).Where(r => ids.Contains(r.EmployeeId)).ToList();
            points.Add(new TrendPoint(day, AvgScore(rows)));
        }
        return points;
    }

    public async Task<IReadOnlyList<LeaderboardRow>> GetLeaderboardAsync(DateOnly today, int? departmentId = null)
    {
        var emps = await Employees(departmentId).ToListAsync();
        var rows = new List<LeaderboardRow>();
        foreach (var e in emps)
        {
            var week = await reports.GetRangeAsync(e.Id, today.AddDays(-6), today);
            var last7 = week.Select(d => d.Score).ToList();
            rows.Add(new LeaderboardRow(e.Id, e.Name, last7[^1], last7));
        }
        return rows.OrderByDescending(r => r.ScoreToday).ToList();
    }

    public async Task<IReadOnlyList<AppTime>> GetTopAppsAsync(DateOnly day, int n, int? departmentId = null)
    {
        var ids = (await Employees(departmentId).Select(e => e.Id).ToListAsync()).ToHashSet();
        var perApp = new Dictionary<string, (TimeSpan Time, Category Cat)>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in (await reports.GetDayAsync(day)).Where(r => ids.Contains(r.EmployeeId)))
            foreach (var a in row.TopApps)
            {
                var cur = perApp.GetValueOrDefault(a.App);
                perApp[a.App] = (cur.Time + a.Time, a.Category);
            }
        return perApp.OrderByDescending(kv => kv.Value.Time).Take(n)
            .Select(kv => new AppTime(kv.Key, kv.Value.Time, kv.Value.Cat)).ToList();
    }

    private IQueryable<Employee> Employees(int? departmentId) =>
        departmentId is int d
            ? db.Employees.Where(e => e.DepartmentId == d).OrderBy(e => e.Name)
            : db.Employees.OrderBy(e => e.Name);

    private static double AvgScore(IReadOnlyList<DaySummary> rows)
    {
        var active = rows.Where(r => r.Active > TimeSpan.Zero).ToList();
        return active.Count > 0 ? active.Average(r => r.Score) : 0;
    }
}
