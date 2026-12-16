using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;
using Server.Pages;

namespace Monitorizare.Tests;

public class WorkScheduleTests
{
    private static Employee Setup(AppDb db, TimeOnly start, TimeOnly end, string days)
    {
        db.WorkSchedules.Add(new WorkSchedule { StartLocal = start, EndLocal = end, WorkDays = days });
        db.Categories.Add(new AppCategory { Pattern = "excel", Category = Category.Productive });
        var e = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
        db.Employees.Add(e);
        db.SaveChanges();
        return e;
    }

    /// <summary>Sesiune care începe la ora RO <paramref name="hourRo"/> în ziua <paramref name="day"/>.</summary>
    private static void AddSession(AppDb db, int empId, DateOnly day, double hourRo, TimeSpan len)
    {
        var startUtc = ReportService.DayStartUtc(day).AddHours(hourRo);
        db.Sessions.Add(new ActivitySession
        {
            EmployeeId = empId, ClientSessionId = Guid.NewGuid(), ProcessName = "EXCEL", WindowTitle = "x",
            StartUtc = startUtc, EndUtc = startUtc + len, IsIdle = false,
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task OutsideHours_NotCounted()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var day = new DateOnly(2026, 12, 16); // miercuri
        var e = Setup(db, new TimeOnly(8, 0), new TimeOnly(18, 0), "0123456");
        AddSession(db, e.Id, day, 7.0, TimeSpan.FromMinutes(30)); // 07:00–07:30 RO, înainte de program

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, day, day)).Single();

        Assert.Equal(TimeSpan.Zero, sum.Active);
    }

    [Fact]
    public async Task AcrossScheduleEnd_Clamped()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var day = new DateOnly(2026, 12, 16);
        var e = Setup(db, new TimeOnly(8, 0), new TimeOnly(18, 0), "0123456");
        AddSession(db, e.Id, day, 17.5, TimeSpan.FromHours(1)); // 17:30–18:30 RO → doar 30 min în program

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, day, day)).Single();

        Assert.Equal(TimeSpan.FromMinutes(30), sum.Active);
    }

    [Fact]
    public async Task NonWorkDay_NotCounted()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var sat = new DateOnly(2026, 12, 19); // sâmbătă (6)
        var e = Setup(db, new TimeOnly(0, 0), new TimeOnly(0, 0), "12345"); // non-stop, dar doar Lu–Vi
        AddSession(db, e.Id, sat, 10.0, TimeSpan.FromHours(1));

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, sat, sat)).Single();

        Assert.Equal(TimeSpan.Zero, sum.Active);
    }

    [Fact]
    public async Task OvernightShift_CountsAcrossMidnight()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var day = new DateOnly(2026, 12, 16); // miercuri
        var e = Setup(db, new TimeOnly(22, 0), new TimeOnly(6, 0), "0123456"); // tură de noapte 22:00–06:00
        AddSession(db, e.Id, day, 23.0, TimeSpan.FromHours(1));  // 23:00–00:00 RO → în program
        AddSession(db, e.Id, day, 2.0, TimeSpan.FromHours(1));   // 02:00–03:00 RO → în program (dimineață)
        AddSession(db, e.Id, day, 12.0, TimeSpan.FromHours(1));  // 12:00–13:00 RO → în afara programului

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, day, day)).Single();

        Assert.Equal(TimeSpan.FromHours(2), sum.Active); // doar cele două ore de noapte/dimineață
    }

    [Fact]
    public async Task OvernightShift_ClampsMorningEdge()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var day = new DateOnly(2026, 12, 16);
        var e = Setup(db, new TimeOnly(22, 0), new TimeOnly(6, 0), "0123456");
        AddSession(db, e.Id, day, 5.5, TimeSpan.FromHours(1)); // 05:30–06:30 RO → doar 30 min până la 06:00

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, day, day)).Single();

        Assert.Equal(TimeSpan.FromMinutes(30), sum.Active);
    }

    [Fact]
    public async Task Settings_EmptyWorkDays_KeepsExistingDays()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        db.WorkSchedules.Add(new WorkSchedule { StartLocal = new(8, 0), EndLocal = new(18, 0), WorkDays = "12345" });
        db.SaveChanges();

        var page = new SettingsModel(db) { WorkStart = "08:00", WorkEnd = "18:00", WorkDaysSel = [] };
        await page.OnPostAsync();

        // Fără gardă, WorkDays ar deveni "" și nu s-ar mai număra nimic.
        Assert.Equal("12345", db.WorkSchedules.Single().WorkDays);
    }

    [Fact]
    public async Task DefaultSchedule_CountsEverything()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var day = new DateOnly(2026, 12, 19); // sâmbătă
        // fără rând WorkSchedule → implicit non-stop, toate zilele
        db.Categories.Add(new AppCategory { Pattern = "excel", Category = Category.Productive });
        var e = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
        db.Employees.Add(e);
        db.SaveChanges();
        AddSession(db, e.Id, day, 3.0, TimeSpan.FromHours(1)); // 03:00 RO, weekend

        var sum = (await new ReportService(db).GetRangeAsync(e.Id, day, day)).Single();

        Assert.Equal(TimeSpan.FromHours(1), sum.Active);
    }
}
