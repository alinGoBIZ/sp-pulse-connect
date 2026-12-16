using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Server.Pages;

public class DepartmentsModel(AppDb db) : PageModel
{
    public record Row(Department Dept, int Count);

    public IReadOnlyList<Row> Items { get; private set; } = [];
    [BindProperty] public string Name { get; set; } = "";

    public async Task OnGetAsync()
    {
        var counts = await db.Employees.Where(e => e.DepartmentId != null)
            .GroupBy(e => e.DepartmentId!.Value).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C);
        Items = await db.Departments.OrderBy(d => d.Name)
            .Select(d => new Row(d, counts.ContainsKey(d.Id) ? counts[d.Id] : 0)).ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var name = Name.Trim();
        if (name.Length > 0)
        {
            db.Departments.Add(new Department { Name = name });
            await db.SaveChangesAsync();
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await db.Employees.Where(e => e.DepartmentId == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.DepartmentId, (int?)null));
        await db.Departments.Where(d => d.Id == id).ExecuteDeleteAsync();
        return RedirectToPage();
    }
}
