using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Updates;
using Monitorizare.Shared;

namespace Monitorizare.Server.Api;

public static class AgentEndpoints
{
    public const int MaxBatch = 500;

    public static void MapAgentApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/agent");

        g.MapPost("/activity", async (HttpContext ctx, ActivityDto[] batch, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;

            if (batch.Length > MaxBatch) return Results.BadRequest($"Maxim {MaxBatch} sesiuni pe lot.");
            if (batch.Any(d => d.EndUtc < d.StartUtc)) return Results.BadRequest("O sesiune se termină înainte să înceapă.");

            var ids = batch.Select(d => d.ClientSessionId).Distinct().ToList();
            var existing = (await db.Sessions.Where(s => ids.Contains(s.ClientSessionId))
                .Select(s => s.ClientSessionId).ToListAsync()).ToHashSet();

            var added = 0;
            foreach (var d in batch)
            {
                if (!existing.Add(d.ClientSessionId)) continue; // deja salvată sau dublură în lot
                db.Sessions.Add(new ActivitySession
                {
                    EmployeeId = emp.Id,
                    ClientSessionId = d.ClientSessionId,
                    ProcessName = Truncate(d.ProcessName, 128),
                    WindowTitle = Truncate(d.WindowTitle, ActivitySession.MaxTitleLength),
                    StartUtc = DateTime.SpecifyKind(d.StartUtc, DateTimeKind.Utc),
                    EndUtc = DateTime.SpecifyKind(d.EndUtc, DateTimeKind.Utc),
                    IsIdle = d.IsIdle,
                });
                added++;
            }
            emp.LastSeenUtc = DateTime.UtcNow; // stare live: agentul tocmai a trimis date
            await db.SaveChangesAsync();
            return Results.Ok(new { accepted = added });
        });

        g.MapPost("/usb", async (HttpContext ctx, UsbEventDto[] batch, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            if (batch.Length > MaxBatch) return Results.BadRequest($"Maxim {MaxBatch} evenimente pe lot.");

            var ids = batch.Select(d => d.ClientId).Distinct().ToList();
            var existing = (await db.UsbEvents.Where(u => ids.Contains(u.ClientId)).Select(u => u.ClientId).ToListAsync()).ToHashSet();
            var added = 0;
            foreach (var d in batch)
            {
                if (!existing.Add(d.ClientId)) continue; // dedupe după ClientId
                db.UsbEvents.Add(new UsbEvent
                {
                    EmployeeId = emp.Id, ClientId = d.ClientId,
                    Action = Truncate(d.Action, 32), DeviceName = Truncate(d.DeviceName, 256),
                    WhenUtc = DateTime.SpecifyKind(d.WhenUtc, DateTimeKind.Utc),
                });
                added++;
            }
            emp.LastSeenUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { accepted = added });
        });

        g.MapPost("/files", async (HttpContext ctx, OpenFileDto[] batch, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            if (batch.Length > MaxBatch) return Results.BadRequest($"Maxim {MaxBatch} fișiere pe lot.");

            var ids = batch.Select(d => d.ClientId).Distinct().ToList();
            var existing = (await db.OpenFiles.Where(f => ids.Contains(f.ClientId)).Select(f => f.ClientId).ToListAsync()).ToHashSet();
            var added = 0;
            foreach (var d in batch)
            {
                if (!existing.Add(d.ClientId)) continue;
                db.OpenFiles.Add(new OpenFile
                {
                    EmployeeId = emp.Id, ClientId = d.ClientId,
                    Path = Truncate(d.Path, 512), WhenUtc = DateTime.SpecifyKind(d.WhenUtc, DateTimeKind.Utc),
                });
                added++;
            }
            emp.LastSeenUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { accepted = added });
        });

        g.MapPost("/keys", async (HttpContext ctx, KeystrokeDto[] batch, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            // Apărare în adâncime: nici informat nu înseamnă taste, dacă managerul nu a activat explicit.
            if (!(await db.Settings.SingleAsync()).KeystrokesEnabled) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (batch.Length > MaxBatch) return Results.BadRequest($"Maxim {MaxBatch} segmente pe lot.");

            var ids = batch.Select(d => d.ClientId).Distinct().ToList();
            var existing = (await db.Keystrokes.Where(k => ids.Contains(k.ClientId)).Select(k => k.ClientId).ToListAsync()).ToHashSet();
            var added = 0;
            foreach (var d in batch)
            {
                if (!existing.Add(d.ClientId)) continue;
                db.Keystrokes.Add(new Keystroke
                {
                    EmployeeId = emp.Id, ClientId = d.ClientId,
                    ProcessName = Truncate(d.ProcessName, 128),
                    WindowTitle = Truncate(d.WindowTitle, ActivitySession.MaxTitleLength),
                    Text = Truncate(d.Text, Keystroke.MaxTextLength),
                    StartUtc = DateTime.SpecifyKind(d.StartUtc, DateTimeKind.Utc),
                    EndUtc = DateTime.SpecifyKind(d.EndUtc, DateTimeKind.Utc),
                });
                added++;
            }
            emp.LastSeenUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { accepted = added });
        });

        g.MapGet("/config", async (HttpContext ctx, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            var s = await db.Settings.SingleAsync();
            return Results.Ok(new AgentConfigDto(s.ScreenshotsEnabled, s.ScreenshotIntervalMinutes, s.IdleThresholdSeconds, s.KeystrokesEnabled));
        });

        g.MapPost("/enroll", async (EnrollRequestDto req, AppDb db, ILoggerFactory lf) =>
        {
            var secret = (await db.Settings.SingleAsync()).EnrollmentSecret;
            if (string.IsNullOrEmpty(secret) || !FixedEquals(secret, req.Secret))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var name = string.IsNullOrWhiteSpace(req.MachineName) ? "PC nou" : Truncate(req.MachineName, 128);
            var emp = new Employee { Name = name, IsInformed = false, AgentToken = Guid.NewGuid().ToString("N") };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();
            lf.CreateLogger("Enroll").LogInformation("Înscriere agent nou: {Name} (neinformat)", name);
            return Results.Ok(new EnrollResponseDto(emp.AgentToken));
        }).RequireRateLimiting("enroll");

        g.MapGet("/update/manifest", async (HttpContext ctx, AppDb db, UpdateService updates) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db, requireInformed: false);
            if (emp is null) return error!;
            var latest = await updates.LatestAsync();
            return latest is null
                ? Results.NoContent()
                : Results.Ok(new UpdateManifestDto(latest.Version, latest.Sha256, latest.SignatureB64));
        });

        g.MapGet("/update/package", async (HttpContext ctx, AppDb db, string version) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db, requireInformed: false);
            if (emp is null) return error!;
            var pkg = await db.AgentPackages.FirstOrDefaultAsync(p => p.Version == version);
            if (pkg is null || !File.Exists(pkg.FilePath)) return Results.NotFound();
            return Results.File(pkg.FilePath, "application/zip", $"agent-{version}.zip");
        });

        g.MapPost("/screenshot", async (HttpContext ctx, IFormFile file, AppDb db, IConfiguration cfg) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            if (!(await db.Settings.SingleAsync()).ScreenshotsEnabled) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (file.Length is 0 or > 5_000_000) return Results.BadRequest("Fișier invalid.");

            var now = DateTime.UtcNow;
            var relative = Path.Combine("screenshots", emp.Id.ToString(), $"{now:yyyyMMddHHmmssfff}.jpg");
            var full = Path.Combine(StorageRoot(cfg), relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await using (var fs = File.Create(full)) await file.CopyToAsync(fs);

            db.Screenshots.Add(new Screenshot { EmployeeId = emp.Id, TakenUtc = now, FilePath = relative });
            await db.SaveChangesAsync();
            return Results.Ok();
        }).DisableAntiforgery();
    }

    public static string StorageRoot(IConfiguration cfg) => cfg["Storage:Root"] ?? "data";

    /// <summary>Comparație în timp constant a două secrete. Se compară hash-urile SHA-256 (lungime fixă),
    /// ca nici lungimea secretului să nu se scurgă prin timing (FixedTimeEquals iese imediat la lungimi diferite).</summary>
    private static bool FixedEquals(string a, string b)
    {
        var ha = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(a));
        var hb = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(b));
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(ha, hb);
    }

    private static async Task<(Employee?, IResult?)> AuthenticateAsync(HttpContext ctx, AppDb db, bool requireInformed = true)
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return (null, Results.Unauthorized());
        var token = header["Bearer ".Length..].Trim();
        var emp = await db.Employees.SingleOrDefaultAsync(e => e.AgentToken == token);
        if (emp is null) return (null, Results.Unauthorized());
        // GDPR: fără informarea angajatului nu se colectează nimic. Descărcarea unui pachet de
        // actualizare (semnat) nu expune date, deci endpointurile de update trec requireInformed:false,
        // ca install-agent.ps1 să poată instala pe un PC nou înainte de marcarea „Informat".
        if (requireInformed && !emp.IsInformed) return (null, Results.StatusCode(StatusCodes.Status403Forbidden));
        // Agentul își raportează versiunea; se persistă la următorul SaveChanges al endpointului.
        var ver = ctx.Request.Headers["X-Agent-Version"].ToString();
        if (!string.IsNullOrWhiteSpace(ver)) emp.AgentVersion = Truncate(ver, 32);
        return (emp, null);
    }

    private static string Truncate(string? s, int max)
    {
        s ??= "";
        if (s.Length <= max) return s;
        // Nu tăia o pereche surogat (emoji etc.) în două.
        var cut = char.IsHighSurrogate(s[max - 1]) ? max - 1 : max;
        return s[..cut];
    }
}
