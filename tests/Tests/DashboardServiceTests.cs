using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Monitorizare.Tests;

public class DashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    private static DashboardService Svc(AppDb db) => new(db, new ReportService(db));

    private static Employee AddEmp(AppDb db, string name, DateTime? lastSeen) =>
        AddEmpAnd(db, name, lastSeen, null);

    private static Employee AddEmpAnd(AppDb db, string name, DateTime? lastSeen, bool? lastIdle)
    {
        var e = new Employee { Name = name, AgentToken = Guid.NewGuid().ToString("N"), IsInformed = true, LastSeenUtc = lastSeen };
        db.Employees.Add(e);
        db.SaveChanges();
        if (lastIdle is bool idle)
        {
            db.Sessions.Add(new ActivitySession
            {
                EmployeeId = e.Id, ClientSessionId = Guid.NewGuid(), ProcessName = "EXCEL", WindowTitle = "x",
                StartUtc = Now.AddMinutes(-3), EndUtc = Now.AddMinutes(-1), IsIdle = idle,
            });
            db.SaveChanges();
        }
        return e;
    }

    [Fact]
    public void LiveFrom_NullLastSeen_IsOffline() =>
        Assert.Equal(LiveState.Offline, DashboardService.LiveFrom(null, false, Now));

    [Fact]
    public void LiveFrom_Over2Min_IsOffline() =>
        Assert.Equal(LiveState.Offline, DashboardService.LiveFrom(Now.AddMinutes(-3), false, Now));

    [Fact]
    public void LiveFrom_RecentIdle_IsIdle() =>
        Assert.Equal(LiveState.Idle, DashboardService.LiveFrom(Now.AddSeconds(-30), true, Now));

    [Fact]
    public void LiveFrom_RecentActive_IsActive() =>
        Assert.Equal(LiveState.Active, DashboardService.LiveFrom(Now.AddSeconds(-30), false, Now));

    [Fact]
    public async Task Kpis_CountsActiveNow()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        AddEmpAnd(db, "Activ", Now.AddSeconds(-20), lastIdle: false);
        AddEmp(db, "Deconectat", Now.AddMinutes(-10));

        var kpis = await Svc(db).GetKpisAsync(Now);

        Assert.Equal(1, kpis.ActiveNow);
    }

    [Fact]
    public async Task Delta_LastWeekZero_IsZeroNotInfinity()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var e = AddEmp(db, "Ana", Now.AddSeconds(-20));
        // activitate doar azi, nimic acum o săptămână
        db.Sessions.Add(new ActivitySession { EmployeeId = e.Id, ClientSessionId = Guid.NewGuid(), ProcessName = "EXCEL", WindowTitle = "x", StartUtc = Now.AddHours(-2), EndUtc = Now.AddHours(-1), IsIdle = false });
        db.SaveChanges();

        var kpis = await Svc(db).GetKpisAsync(Now);

        Assert.False(double.IsInfinity(kpis.ScoreDeltaVsLastWeek));
        Assert.False(double.IsNaN(kpis.ScoreDeltaVsLastWeek));
        Assert.Equal(0.0, kpis.ScoreDeltaVsLastWeek);
    }

    [Fact]
    public async Task Live_ListsStatePerEmployee()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        AddEmpAnd(db, "Activ", Now.AddSeconds(-20), lastIdle: false);
        AddEmpAnd(db, "Inactiv", Now.AddSeconds(-20), lastIdle: true);
        AddEmp(db, "Deconectat", null);

        var live = await Svc(db).GetLiveAsync(Now);

        Assert.Equal(LiveState.Active, live.Single(l => l.Name == "Activ").State);
        Assert.Equal(LiveState.Idle, live.Single(l => l.Name == "Inactiv").State);
        Assert.Equal(LiveState.Offline, live.Single(l => l.Name == "Deconectat").State);
    }

    [Fact]
    public void SchemaEnsurer_AddsMissingTableAndColumn()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            // „Bază veche”: doar tabela Employees, fără coloana LastSeenUtc, fără celelalte tabele.
            cmd.CommandText = "CREATE TABLE \"Employees\" (\"Id\" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, \"Name\" TEXT NOT NULL, \"AgentToken\" TEXT NOT NULL, \"IsInformed\" INTEGER NOT NULL, \"InformedAtUtc\" TEXT NULL)";
            cmd.ExecuteNonQuery();
        }
        var db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(conn).Options);

        SchemaEnsurer.Ensure(db);

        db.Employees.Add(new Employee { Name = "A", AgentToken = "t", IsInformed = true, LastSeenUtc = DateTime.UtcNow });
        db.SaveChanges();
        Assert.NotNull(db.Employees.Single().LastSeenUtc);
        Assert.Empty(db.Sessions); // tabela Sessions a fost creată
        conn.Dispose();
    }

    [Fact]
    public void SchemaEnsurer_AddsNonNullableColumn_WithDefault_DoesNotCrashOnRead()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            // „Bază veche”: Settings fără coloana (non-nullable) KeystrokesEnabled, cu un rând deja prezent.
            cmd.CommandText =
                "CREATE TABLE \"Settings\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"ScreenshotsEnabled\" INTEGER NOT NULL, " +
                "\"ScreenshotIntervalMinutes\" INTEGER NOT NULL, \"IdleThresholdSeconds\" INTEGER NOT NULL);" +
                "INSERT INTO \"Settings\" (\"Id\",\"ScreenshotsEnabled\",\"ScreenshotIntervalMinutes\",\"IdleThresholdSeconds\") VALUES (1,0,10,300);";
            cmd.ExecuteNonQuery();
        }
        var db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(conn).Options);

        SchemaEnsurer.Ensure(db);

        // Înainte de reparație: db.Settings.Single() arunca (SQL NULL → bool non-nullable).
        var s = db.Settings.Single();
        Assert.False(s.KeystrokesEnabled);
        conn.Dispose();
    }
}
