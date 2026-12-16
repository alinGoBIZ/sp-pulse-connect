using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Updates;
using Monitorizare.Shared;

namespace Server.Pages;

[RequestSizeLimit(209_715_200)]
[RequestFormLimits(MultipartBodyLengthLimit = 209_715_200)]
public class UpdatesModel(AppDb db, UpdateService updates) : PageModel
{
    public IReadOnlyList<AgentPackage> Packages { get; private set; } = [];
    public IReadOnlyList<Employee> Agents { get; private set; } = [];
    public string? LatestVersion { get; private set; }
    [TempData] public string? Msg { get; set; }

    public async Task OnGetAsync()
    {
        Packages = await db.AgentPackages.OrderByDescending(p => p.UploadedUtc).ToListAsync();
        LatestVersion = (await updates.LatestAsync())?.Version;
        Agents = await db.Employees.OrderBy(e => e.Name).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync(IFormFile? zip, IFormFile? manifest)
    {
        if (zip is null || manifest is null)
        {
            Msg = "Alege pachetul (.zip) și manifestul (.json).";
            return RedirectToPage();
        }

        using var zs = new MemoryStream();
        await zip.CopyToAsync(zs);

        UpdateManifestDto? m;
        try
        {
            using var mr = new StreamReader(manifest.OpenReadStream());
            m = JsonSerializer.Deserialize<UpdateManifestDto>(await mr.ReadToEndAsync(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException) { Msg = "Manifest invalid (nu este JSON)."; return RedirectToPage(); }

        if (m is null) { Msg = "Manifest invalid."; return RedirectToPage(); }

        var (ok, err) = await updates.AddPackageAsync(zs.ToArray(), m);
        Msg = ok ? $"Versiunea {m.Version} a fost publicată." : $"Eroare: {err}";
        return RedirectToPage();
    }
}
