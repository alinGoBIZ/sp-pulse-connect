using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Alerts;
using Monitorizare.Server.Data;

namespace Server.Pages;

public class AlertsModel(AppDb db, AlertService alerts) : PageModel
{
    public IReadOnlyList<FiredAlert> Active { get; private set; } = [];
    public IReadOnlyList<AlertRule> Rules { get; private set; } = [];

    [BindProperty] public AlertType NewType { get; set; }
    [BindProperty] public int NewThreshold { get; set; } = 60;

    public static string TypeLabel(AlertType t) => t switch
    {
        AlertType.UnproductiveOver => "Timp neproductiv azi peste prag (minute)",
        AlertType.IdleOver => "Inactivitate azi peste prag (minute)",
        AlertType.AgentOfflineDays => "Agent offline de X zile",
        _ => t.ToString(),
    };

    public static string Unit(AlertType t) => t == AlertType.AgentOfflineDays ? "zile" : "minute";

    public async Task OnGetAsync()
    {
        Active = await alerts.ActiveAsync();
        Rules = await db.AlertRules.OrderBy(r => r.Id).ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        db.AlertRules.Add(new AlertRule { Type = NewType, Threshold = Math.Clamp(NewThreshold, 1, 100000), Enabled = true });
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var r = await db.AlertRules.FindAsync(id);
        if (r is not null) { r.Enabled = !r.Enabled; await db.SaveChangesAsync(); }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await db.AlertRules.Where(r => r.Id == id).ExecuteDeleteAsync();
        return RedirectToPage();
    }
}
