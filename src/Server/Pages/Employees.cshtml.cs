using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Server.Pages;

public class EmployeesModel(AppDb db) : PageModel
{
    public IReadOnlyList<Employee> Employees { get; private set; } = [];
    public IReadOnlyList<Department> Departments { get; private set; } = [];
    [BindProperty] public string NewName { get; set; } = "";
    /// <summary>Tokenul se afișează doar imediat după generare.</summary>
    [TempData] public string? ShownToken { get; set; }
    [TempData] public int? ShownTokenFor { get; set; }

    public static string NewAgentToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public async Task OnGetAsync()
    {
        Employees = await db.Employees.OrderBy(e => e.Name).ToListAsync();
        Departments = await db.Departments.OrderBy(d => d.Name).ToListAsync();
    }

    public async Task<IActionResult> OnPostAssignAsync(int id, int? departmentId)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp is null) return NotFound();
        emp.DepartmentId = departmentId == 0 ? null : departmentId;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var name = NewName.Trim();
        if (name.Length == 0) return RedirectToPage();
        var emp = new Employee { Name = name, AgentToken = NewAgentToken(), IsInformed = false };
        db.Employees.Add(emp);
        await db.SaveChangesAsync();
        ShownToken = emp.AgentToken;
        ShownTokenFor = emp.Id;
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostInformedAsync(int id)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp is null) return NotFound();
        emp.IsInformed = true;
        emp.InformedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSuspendAsync(int id)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp is null) return NotFound();
        emp.IsInformed = false;
        emp.InformedAtUtc = null;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostNewTokenAsync(int id)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp is null) return NotFound();
        emp.AgentToken = NewAgentToken();
        await db.SaveChangesAsync();
        ShownToken = emp.AgentToken;
        ShownTokenFor = emp.Id;
        return RedirectToPage();
    }
}
