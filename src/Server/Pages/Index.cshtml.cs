using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Server.Pages;

public class IndexModel(DashboardService dash, AppDb db) : PageModel
{
    public DateOnly Today { get; private set; }
    public int? Dept { get; private set; }
    public IReadOnlyList<Department> Departments { get; private set; } = [];
    public DashboardKpis Kpis { get; private set; } = new(0, TimeSpan.Zero, 0, 0);
    public IReadOnlyList<LiveStatus> Live { get; private set; } = [];
    public IReadOnlyList<TrendPoint> Trend { get; private set; } = [];
    public IReadOnlyList<LeaderboardRow> Leaderboard { get; private set; } = [];
    public IReadOnlyList<AppTime> TopApps { get; private set; } = [];

    public async Task OnGetAsync(int? dept)
    {
        var now = DateTime.UtcNow;
        Today = Fmt.TodayRo();
        Dept = dept;
        Departments = await db.Departments.OrderBy(d => d.Name).ToListAsync();
        Kpis = await dash.GetKpisAsync(now, dept);
        Live = await dash.GetLiveAsync(now, dept);
        Trend = await dash.GetTeamTrendAsync(Today, 30, dept);
        Leaderboard = await dash.GetLeaderboardAsync(Today, dept);
        TopApps = await dash.GetTopAppsAsync(Today, 8, dept);
    }
}
