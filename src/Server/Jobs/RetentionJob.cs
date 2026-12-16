using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Api;
using Monitorizare.Server.Data;

namespace Monitorizare.Server.Jobs;

/// <summary>Șterge zilnic datele mai vechi de 30 de zile (GDPR: păstrare limitată).</summary>
public class RetentionJob(IServiceScopeFactory scopes, IConfiguration cfg, ILogger<RetentionJob> log) : BackgroundService
{
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDb>();
                var removed = await PurgeAsync(db, DateTime.UtcNow, AgentEndpoints.StorageRoot(cfg));
                if (removed > 0) log.LogInformation("Șterse {Count} înregistrări mai vechi de 30 de zile", removed);
            }
            catch (Exception ex) { log.LogError(ex, "Ștergerea datelor vechi a eșuat"); }

            try { await Task.Delay(TimeSpan.FromHours(1), ct); }
            catch (TaskCanceledException) { return; }
        }
    }

    public static async Task<int> PurgeAsync(AppDb db, DateTime nowUtc, string storageRoot)
    {
        var cutoff = nowUtc - RetentionPeriod;

        var oldShots = await db.Screenshots.Where(s => s.TakenUtc < cutoff).ToListAsync();
        foreach (var shot in oldShots)
        {
            var root = Path.GetFullPath(Path.Combine(storageRoot, "screenshots"));
            var full = Path.GetFullPath(Path.Combine(storageRoot, shot.FilePath));
            if (full.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) && File.Exists(full)) File.Delete(full);
        }
        db.Screenshots.RemoveRange(oldShots);
        await db.SaveChangesAsync();

        var sessions = await db.Sessions.Where(s => s.EndUtc < cutoff).ExecuteDeleteAsync();
        var usb = await db.UsbEvents.Where(u => u.WhenUtc < cutoff).ExecuteDeleteAsync();
        var files = await db.OpenFiles.Where(f => f.WhenUtc < cutoff).ExecuteDeleteAsync();
        return sessions + oldShots.Count + usb + files;
    }
}

