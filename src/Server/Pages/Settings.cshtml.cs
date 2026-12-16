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
    [TempData] public string? Saved { get; set; }

    public async Task OnGetAsync()
    {
        var s = await db.Settings.SingleAsync();
        ScreenshotsEnabled = s.ScreenshotsEnabled;
        ScreenshotIntervalMinutes = s.ScreenshotIntervalMinutes;
        IdleThresholdMinutes = s.IdleThresholdSeconds / 60;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var s = await db.Settings.SingleAsync();
        s.ScreenshotsEnabled = ScreenshotsEnabled;
        s.ScreenshotIntervalMinutes = Math.Clamp(ScreenshotIntervalMinutes, 1, 240);
        s.IdleThresholdSeconds = Math.Clamp(IdleThresholdMinutes, 1, 60) * 60;
        await db.SaveChangesAsync();
        Saved = "Setările au fost salvate. Agenții le preiau în cel mult 10 minute.";
        return RedirectToPage();
    }
}
