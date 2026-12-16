using Microsoft.EntityFrameworkCore;

namespace Monitorizare.Server.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<ActivitySession> Sessions => Set<ActivitySession>();
    public DbSet<AppCategory> Categories => Set<AppCategory>();
    public DbSet<Screenshot> Screenshots => Set<Screenshot>();
    public DbSet<Settings> Settings => Set<Settings>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<WorkSchedule> WorkSchedules => Set<WorkSchedule>();
    public DbSet<Monitorizare.Server.Alerts.AlertRule> AlertRules => Set<Monitorizare.Server.Alerts.AlertRule>();
    public DbSet<UsbEvent> UsbEvents => Set<UsbEvent>();
    public DbSet<OpenFile> OpenFiles => Set<OpenFile>();
    public DbSet<AgentPackage> AgentPackages => Set<AgentPackage>();
    public DbSet<Keystroke> Keystrokes => Set<Keystroke>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Employee>().HasIndex(e => e.AgentToken).IsUnique();
        b.Entity<ActivitySession>().HasIndex(s => s.ClientSessionId).IsUnique();
        b.Entity<ActivitySession>().HasIndex(s => new { s.EmployeeId, s.StartUtc });
        b.Entity<ActivitySession>().Property(s => s.WindowTitle).HasMaxLength(ActivitySession.MaxTitleLength);
        b.Entity<Screenshot>().HasIndex(s => new { s.EmployeeId, s.TakenUtc });
        b.Entity<Settings>().HasData(new Settings());

        // SQLite pierde DateTimeKind; toate orele sunt UTC.
        foreach (var et in b.Model.GetEntityTypes())
            foreach (var p in et.GetProperties().Where(p => p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)))
                p.SetValueConverter(p.ClrType == typeof(DateTime)
                    ? new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
                    : new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v));
    }
}
