using Microsoft.AspNetCore.Mvc.RazorPages;
using Monitorizare.Server.Reports;

namespace Server.Pages;

public class IndexModel(DashboardService dash) : PageModel
{
    public DateOnly Today { get; private set; }
    public DashboardKpis Kpis { get; private set; } = new(0, TimeSpan.Zero, 0, 0);
    public IReadOnlyList<LiveStatus> Live { get; private set; } = [];
    public IReadOnlyList<TrendPoint> Trend { get; private set; } = [];
    public IReadOnlyList<LeaderboardRow> Leaderboard { get; private set; } = [];
    public IReadOnlyList<AppTime> TopApps { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var now = DateTime.UtcNow;
        Today = Fmt.TodayRo();
        Kpis = await dash.GetKpisAsync(now);
        Live = await dash.GetLiveAsync(now);
        Trend = await dash.GetTeamTrendAsync(Today, 30);
        Leaderboard = await dash.GetLeaderboardAsync(Today);
        TopApps = await dash.GetTopAppsAsync(Today, 8);
    }
}
