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
            var now = DateTime.UtcNow;
            var policy = await CollectionPolicyAsync(db);
            foreach (var d in batch)
            {
                if (d.EndUtc - d.StartUtc > TimeSpan.FromMinutes(5) || !policy.IsWithinWorkSchedule(DateTime.SpecifyKind(d.StartUtc, DateTimeKind.Utc)) || !policy.IsWithinWorkSchedule(DateTime.SpecifyKind(d.EndUtc > d.StartUtc ? d.EndUtc.AddTicks(-1) : d.EndUtc, DateTimeKind.Utc)) || d.StartUtc < now.AddDays(-30) || d.EndUtc < now.AddDays(-30) || d.EndUtc > now.AddMinutes(5) || (emp.InformedAtUtc is DateTime informed && d.StartUtc < informed)) continue;
                if (!existing.Add(d.ClientSessionId)) continue; // deja salvată sau dublură în lot
                db.Sessions.Add(new ActivitySession
                {
                    EmployeeId = emp.Id,
                    ClientSessionId = d.ClientSessionId,
                    ProcessName = Truncate(d.ProcessName, 128),
                    WindowTitle = "", // minimizare: nu persistăm titlurile ferestrelor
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
            var now = DateTime.UtcNow;
            var policy = await CollectionPolicyAsync(db);
            foreach (var d in batch)
            {
                if (!policy.IsWithinWorkSchedule(DateTime.SpecifyKind(d.WhenUtc, DateTimeKind.Utc)) || d.WhenUtc < now.AddDays(-30) || d.WhenUtc > now.AddMinutes(5) || (emp.InformedAtUtc is DateTime informed && d.WhenUtc < informed)) continue;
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

        // Endpointuri vechi: refuz definitiv; nu citim și nu stocăm corpul cererii.
        g.MapPost("/keys", () => Results.StatusCode(StatusCodes.Status410Gone));
        g.MapPost("/files", () => Results.StatusCode(StatusCodes.Status410Gone));
        g.MapGet("/config", async (HttpContext ctx, AppDb db) =>
        {
            var (emp, error) = await AuthenticateAsync(ctx, db);
            if (emp is null) return error!;
            var policy = await CollectionPolicyAsync(db);
            await db.SaveChangesAsync();
            return Results.Ok(policy);
        });

        g.MapPost("/enroll", async (EnrollRequestDto req, AppDb db, ILoggerFactory lf) =>
        {
            var secret = (await db.Settings.SingleAsync()).EnrollmentSecret;
            if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(req.Secret) || !FixedEquals(secret, req.Secret))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            if (string.IsNullOrWhiteSpace(req.Secret)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var name = string.IsNullOrWhiteSpace(req.MachineName) ? "PC nou" : Truncate(req.MachineName, 128);
            var emp = new Employee { Name = name, IsInformed = false, AgentToken = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)) };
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

        g.MapPost("/screenshot", () => Results.StatusCode(StatusCodes.Status410Gone));
    }

    private static async Task<AgentConfigDto> CollectionPolicyAsync(AppDb db)
    {
        var settings = await db.Settings.SingleAsync();
        var w = await db.WorkSchedules.OrderBy(x => x.Id).FirstOrDefaultAsync()
            ?? new WorkSchedule { StartLocal = new(8, 0), EndLocal = new(18, 0), WorkDays = "12345" };
        return new AgentConfigDto(false, 10, settings.IdleThresholdSeconds, w.StartLocal.ToString("HH:mm"), w.EndLocal.ToString("HH:mm"), w.WorkDays);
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
        // Versiunea minimă este o gardă de compatibilitate, nu un factor de autentificare.
        if (requireInformed && (!Version.TryParse(ver, out var version) || version < new Version(1, 1, 0)))
            return (null, Results.StatusCode(StatusCodes.Status403Forbidden));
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

