using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Server.Pages;

public class IndexModel(ReportService reports, AppDb db) : PageModel
{
    public DateOnly Day { get; private set; }
    public IReadOnlyList<DaySummary> Rows { get; private set; } = [];
    public HashSet<int> NotInformed { get; private set; } = [];

    public async Task OnGetAsync(DateOnly? day)
    {
        Day = day ?? Fmt.TodayRo();
        Rows = await reports.GetDayAsync(Day);
        NotInformed = (await db.Employees.Where(e => !e.IsInformed).Select(e => e.Id).ToListAsync()).ToHashSet();
    }
}
