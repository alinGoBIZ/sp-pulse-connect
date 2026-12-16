using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Server.Pages;

/// <summary>Raport CSV (separator „;”, BOM UTF-8) care se deschide direct în Excel cu setări românești.</summary>
public class ExportModel(AppDb db, ReportService reports) : PageModel
{
    public async Task<IActionResult> OnGetAsync(int employeeId, DateOnly from, DateOnly to)
    {
        var emp = await db.Employees.FindAsync(employeeId);
        if (emp is null) return NotFound();
        if (to < from || to.DayNumber - from.DayNumber > 366) return BadRequest("Interval invalid.");

        var sb = new StringBuilder();
        sb.Append("Data;Activ (ore);Inactiv (ore);Productiv (ore);Scor\r\n");
        foreach (var d in await reports.GetRangeAsync(employeeId, from, to))
            sb.Append($"{d.Day:yyyy-MM-dd};{Fmt.Hours(d.Active)};{Fmt.Hours(d.Idle)};{Fmt.Hours(d.Productive)};{Fmt.Percent(d.Score)}\r\n");

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var safeName = string.Concat(emp.Name.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        return File(bytes, "text/csv", $"raport_{safeName}_{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
}
