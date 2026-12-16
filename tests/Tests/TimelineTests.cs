using Monitorizare.Server.Data;
using Monitorizare.Server.Reports;

namespace Monitorizare.Tests;

public class TimelineTests
{
    private static Employee Seed(AppDb db)
    {
        var e = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
        db.Employees.Add(e);
        db.Categories.Add(new AppCategory { Pattern = "excel", Category = Category.Productive });
        db.SaveChanges();
        return e;
    }

    private static void AddSession(AppDb db, int empId, string proc, DateTime startUtc, TimeSpan len, bool idle = false) =>
        db.Sessions.Add(new ActivitySession
        {
            EmployeeId = empId, ClientSessionId = Guid.NewGuid(), ProcessName = proc, WindowTitle = proc,
            StartUtc = startUtc, EndUtc = startUtc + len, IsIdle = idle,
        });

    [Fact]
    public async Task Timeline_SegmentsCoverDay_InOrder()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var e = Seed(db);
        var baseUtc = new DateTime(2026, 12, 16, 7, 0, 0, DateTimeKind.Utc); // 09:00 RO
        AddSession(db, e.Id, "EXCEL", baseUtc, TimeSpan.FromHours(1));
        AddSession(db, e.Id, "chrome", baseUtc.AddHours(1), TimeSpan.FromMinutes(30), idle: false);
        db.SaveChanges();

        var tl = await new ReportService(db).GetDayTimelineAsync(e.Id, new DateOnly(2026, 12, 16));

        Assert.Equal(2, tl.Count);
        Assert.Equal("EXCEL", tl[0].App);
        Assert.Equal(Category.Productive, tl[0].Category);
        Assert.True(tl[0].EndRo <= tl[1].StartRo);
        Assert.Equal(9, tl[0].StartRo.Hour);
    }

    [Fact]
    public async Task Heatmap_BucketsByHourRo()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var e = Seed(db);
        // 07:30–08:30 UTC = 09:30–10:30 RO (iarna UTC+2)
        AddSession(db, e.Id, "EXCEL", new DateTime(2026, 12, 16, 7, 30, 0, DateTimeKind.Utc), TimeSpan.FromHours(1));
        db.SaveChanges();

        var cells = await new ReportService(db).GetHourHeatmapAsync(e.Id, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 16));

        Assert.Equal(TimeSpan.FromMinutes(30), cells.Single(c => c.Hour == 9).Active);
        Assert.Equal(TimeSpan.FromMinutes(30), cells.Single(c => c.Hour == 10).Active);
    }

    [Fact]
    public async Task Heatmap_SkipsIdle()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var e = Seed(db);
        AddSession(db, e.Id, "", new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(1), idle: true);
        db.SaveChanges();

        var cells = await new ReportService(db).GetHourHeatmapAsync(e.Id, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 16));

        Assert.Empty(cells);
    }
}
