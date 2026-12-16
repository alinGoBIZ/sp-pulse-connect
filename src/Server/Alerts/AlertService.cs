using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;
using Server.Pages;

namespace Monitorizare.Server.Alerts;

/// <summary>Strânge regulile, rezumatele de azi și starea live, apoi evaluează alertele active.</summary>
public class AlertService(AppDb db, DashboardService dash, ReportService reports)
{
    public async Task<IReadOnlyList<FiredAlert>> ActiveAsync()
    {
        var rules = await db.AlertRules.Where(r => r.Enabled).ToListAsync();
        if (rules.Count == 0) return [];
        var today = await reports.GetDayAsync(Fmt.TodayRo());
        var live = await dash.GetLiveAsync(DateTime.UtcNow);
        return AlertEvaluator.Evaluate(rules, today, live, DateTime.UtcNow);
    }
}
