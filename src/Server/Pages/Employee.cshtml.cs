using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Api;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Server.Pages;

public class EmployeeModel(AppDb db, ReportService reports, IConfiguration cfg) : PageModel
{
    public record Row(DateTime StartRo, DateTime EndRo, string App, string Title, bool IsIdle, Category Category);

    public Employee Employee { get; private set; } = null!;
    public DateOnly Day { get; private set; }
    public DaySummary Summary { get; private set; } = null!;
    public IReadOnlyList<Row> Rows { get; private set; } = [];
    public IReadOnlyList<TimelineSegment> Timeline { get; private set; } = [];
    public IReadOnlyList<HeatCell> Heatmap { get; private set; } = [];
    public IReadOnlyList<Screenshot> Screenshots { get; private set; } = [];
    public IReadOnlyList<UsbEvent> UsbEvents { get; private set; } = [];
    public IReadOnlyList<OpenFile> OpenFiles { get; private set; } = [];
    public IReadOnlyList<Keystroke> Keystrokes { get; private set; } = [];
    public WorkSchedule Schedule { get; private set; } = new();

    /// <summary>Fereastra barei zilei (ora RO).</summary>
    public const int BarStartHour = 7;
    public const int BarEndHour = 19;

    public async Task<IActionResult> OnGetAsync(int id, DateOnly? day)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp is null) return NotFound();
        Employee = emp;
        Day = day ?? Fmt.TodayRo();
        Summary = (await reports.GetRangeAsync(id, Day, Day)).Single();

        var classifier = new AppClassifier(await db.Categories.OrderBy(c => c.Id).ToListAsync());
        Rows = (await reports.GetSessionsAsync(id, Day))
            .Select(s => new Row(ReportService.ToRomania(s.StartUtc), ReportService.ToRomania(s.EndUtc), s.ProcessName, s.WindowTitle, s.IsIdle,
                s.IsIdle ? Category.Neutral : classifier.Classify(s.ProcessName, s.WindowTitle)))
            .ToList();

        Schedule = await db.WorkSchedules.OrderBy(x => x.Id).FirstOrDefaultAsync() ?? new WorkSchedule();
        Timeline = await reports.GetDayTimelineAsync(id, Day);
        Heatmap = await reports.GetHourHeatmapAsync(id, Day.AddDays(-27), Day);

        var from = ReportService.DayStartUtc(Day);
        var to = ReportService.DayStartUtc(Day.AddDays(1));
        Screenshots = await db.Screenshots.Where(s => s.EmployeeId == id && s.TakenUtc >= from && s.TakenUtc < to)
            .OrderBy(s => s.TakenUtc).ToListAsync();
        UsbEvents = await db.UsbEvents.Where(u => u.EmployeeId == id && u.WhenUtc >= from && u.WhenUtc < to)
            .OrderBy(u => u.WhenUtc).ToListAsync();
        OpenFiles = await db.OpenFiles.Where(f => f.EmployeeId == id && f.WhenUtc >= from && f.WhenUtc < to)
            .OrderBy(f => f.WhenUtc).ToListAsync();
        Keystrokes = await db.Keystrokes.Where(k => k.EmployeeId == id && k.StartUtc >= from && k.StartUtc < to)
            .OrderBy(k => k.StartUtc).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnGetScreenshotAsync(long shotId)
    {
        var shot = await db.Screenshots.FindAsync(shotId);
        if (shot is null) return NotFound();
        var root = Path.GetFullPath(AgentEndpoints.StorageRoot(cfg));
        var full = Path.GetFullPath(Path.Combine(root, shot.FilePath));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(full)) return NotFound();
        return PhysicalFile(full, "image/jpeg");
    }
}
