using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Server.Pages;

public class SettingsModel(AppDb db) : PageModel
{
    [BindProperty] public bool ScreenshotsEnabled { get; set; }
    [BindProperty] public int ScreenshotIntervalMinutes { get; set; }
    [BindProperty] public int IdleThresholdMinutes { get; set; }
    [BindProperty] public bool KeystrokesEnabled { get; set; }
    [BindProperty] public string EnrollmentSecret { get; set; } = "";
    [BindProperty] public string WorkStart { get; set; } = "08:00";
    [BindProperty] public string WorkEnd { get; set; } = "18:00";
    [BindProperty] public List<int> WorkDaysSel { get; set; } = [];
    [TempData] public string? Saved { get; set; }

    /// <summary>Zilele în ordinea afișării: Lu…Du, cu valoarea DayOfWeek.</summary>
    public static readonly (int Value, string Label)[] DayChoices =
        [(1, "Luni"), (2, "Marți"), (3, "Miercuri"), (4, "Joi"), (5, "Vineri"), (6, "Sâmbătă"), (0, "Duminică")];

    public async Task OnGetAsync()
    {
        var s = await db.Settings.SingleAsync();
        ScreenshotsEnabled = s.ScreenshotsEnabled;
        ScreenshotIntervalMinutes = s.ScreenshotIntervalMinutes;
        IdleThresholdMinutes = s.IdleThresholdSeconds / 60;
        KeystrokesEnabled = s.KeystrokesEnabled;
        EnrollmentSecret = s.EnrollmentSecret;

        var w = await db.WorkSchedules.OrderBy(x => x.Id).FirstOrDefaultAsync() ?? new WorkSchedule { StartLocal = new(8, 0), EndLocal = new(18, 0), WorkDays = "12345" };
        WorkStart = w.StartLocal.ToString("HH:mm");
        WorkEnd = w.EndLocal.ToString("HH:mm");
        WorkDaysSel = w.WorkDays.Select(c => c - '0').ToList();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var s = await db.Settings.SingleAsync();
        s.ScreenshotsEnabled = ScreenshotsEnabled;
        s.ScreenshotIntervalMinutes = Math.Clamp(ScreenshotIntervalMinutes, 1, 240);
        s.IdleThresholdSeconds = Math.Clamp(IdleThresholdMinutes, 1, 60) * 60;
        s.KeystrokesEnabled = KeystrokesEnabled;
        s.EnrollmentSecret = (EnrollmentSecret ?? "").Trim();

        var w = await db.WorkSchedules.OrderBy(x => x.Id).FirstOrDefaultAsync();
        if (w is null) { w = new WorkSchedule(); db.WorkSchedules.Add(w); }
        w.StartLocal = TimeOnly.TryParse(WorkStart, out var st) ? st : new(0, 0);
        w.EndLocal = TimeOnly.TryParse(WorkEnd, out var en) ? en : new(0, 0);
        var days = WorkDaysSel.Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList();
        // Fără nicio zi lucrătoare nu s-ar mai număra nimic în panou: păstrăm zilele existente și avertizăm.
        var noDays = days.Count == 0;
        if (!noDays)
            w.WorkDays = string.Concat(days.Select(d => (char)('0' + d)));
        else if (string.IsNullOrEmpty(w.WorkDays))
            w.WorkDays = "12345"; // schemă nouă fără zile → Luni–Vineri implicit

        await db.SaveChangesAsync();
        Saved = noDays
            ? "Setările au fost salvate, dar nu a fost bifată nicio zi lucrătoare — am păstrat zilele dinainte."
            : "Setările au fost salvate. Agenții le preiau în cel mult 10 minute.";
        return RedirectToPage();
    }
}
