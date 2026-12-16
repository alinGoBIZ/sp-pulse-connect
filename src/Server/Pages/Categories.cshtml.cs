using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Server.Pages;

public class CategoriesModel(AppDb db) : PageModel
{
    public IReadOnlyList<AppCategory> Items { get; private set; } = [];
    [BindProperty] public string Pattern { get; set; } = "";
    [BindProperty] public Category Category { get; set; } = Category.Productive;

    public async Task OnGetAsync() => Items = await db.Categories.OrderBy(c => c.Id).ToListAsync();

    public async Task<IActionResult> OnPostAddAsync()
    {
        var p = Pattern.Trim();
        if (p.Length > 0)
        {
            db.Categories.Add(new AppCategory { Pattern = p, Category = Category });
            await db.SaveChangesAsync();
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await db.Categories.Where(c => c.Id == id).ExecuteDeleteAsync();
        return RedirectToPage();
    }
}
