using Monitorizare.Server.Data;
using Monitorizare.Server.Jobs;
using Monitorizare.Server.Reports;

namespace Monitorizare.Tests;

public class ReportTests
{
    private static readonly DateTime Base = new(2026, 12, 16, 7, 0, 0, DateTimeKind.Utc); // 09:00 ora RO

    private static void AddSession(AppDb db, int empId, string proc, string title, DateTime start, TimeSpan len, bool idle = false) =>
        db.Sessions.Add(new ActivitySession
        {
            EmployeeId = empId, ClientSessionId = Guid.NewGuid(), ProcessName = proc, WindowTitle = title,
            StartUtc = start, EndUtc = start + len, IsIdle = idle,
        });

    [Fact]
    public void Classify_MatchesTitle()
    {
        var c = new AppClassifier(new[] { new AppCategory { Pattern = "youtube", Category = Category.Unproductive } });
        Assert.Equal(Category.Unproductive, c.Classify("chrome", "Video - YouTube - Chrome"));
        Assert.Equal(Category.Neutral, c.Classify("notepad", "fara titlu"));
    }

    [Fact]
    public void Classify_MatchesProcess_FirstPatternWins()
    {
        var c = new AppClassifier(new[]
        {
            new AppCategory { Pattern = "excel", Category = Category.Productive },
            new AppCategory { Pattern = "raport", Category = Category.Unproductive },
        });
        Assert.Equal(Category.Productive, c.Classify("EXCEL", "raport.xlsx"));
    }

    [Fact]
    public async Task Score_IsProductiveOverActive()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var emp = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
        db.Employees.Add(emp);
        db.Categories.Add(new AppCategory { Pattern = "excel", Category = Category.Productive });
        db.SaveChanges();
        AddSession(db, emp.Id, "EXCEL", "buget.xlsx", Base, TimeSpan.FromHours(2));
        AddSession(db, emp.Id, "notepad", "note", Base.AddHours(2), TimeSpan.FromHours(2));
        AddSession(db, emp.Id, "", "", Base.AddHours(4), TimeSpan.FromHours(1), idle: true);
        db.SaveChanges();

        var day = (await new ReportService(db).GetDayAsync(new DateOnly(2026, 12, 16))).Single();

        Assert.Equal(TimeSpan.FromHours(4), day.Active);
        Assert.Equal(TimeSpan.FromHours(1), day.Idle);
        Assert.Equal(TimeSpan.FromHours(2), day.Productive);
        Assert.Equal(0.5, day.Score, 3);
        Assert.Equal("EXCEL", day.TopApps[0].App);
    }

    [Theory]
    [InlineData("EXCEL", "Buget.xlsx - Excel", "EXCEL")]
    [InlineData("chrome", "YouTube - Google Chrome", "YouTube (chrome)")]
    [InlineData("msedge", "", "msedge")]
    public void AppLabel_SplitsBrowsersBySite(string proc, string title, string expected) =>
        Assert.Equal(expected, ReportService.AppLabel(proc, title));

    [Fact]
    public async Task Score_ZeroWhenNoActivity()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        db.Employees.Add(new Employee { Name = "Ana", AgentToken = "t", IsInformed = true });
        db.SaveChanges();

        var day = (await new ReportService(db).GetDayAsync(new DateOnly(2026, 12, 16))).Single();

        Assert.Equal(0, day.Score);
        Assert.Equal(TimeSpan.Zero, day.Active);
    }

    [Fact]
    public async Task SessionAcrossMidnight_SplitByRomanianDay()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var emp = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
        db.Employees.Add(emp);
        db.SaveChanges();
        // 21:58–22:03 UTC = 23:58–00:03 ora României (UTC+2 iarna)
        AddSession(db, emp.Id, "EXCEL", "x", new DateTime(2026, 12, 16, 21, 58, 0, DateTimeKind.Utc), TimeSpan.FromMinutes(5));
        db.SaveChanges();

        var range = await new ReportService(db).GetRangeAsync(emp.Id, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 17));

        Assert.Equal(TimeSpan.FromMinutes(2), range.Single(d => d.Day == new DateOnly(2026, 12, 16)).Active);
        Assert.Equal(TimeSpan.FromMinutes(3), range.Single(d => d.Day == new DateOnly(2026, 12, 17)).Active);
    }

    [Fact]
    public async Task Purge_RemovesOlderThan30Days()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var root = Path.Combine(Path.GetTempPath(), "mon-purge-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path.Combine(root, "screenshots"));
        try
        {
            var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            var emp = new Employee { Name = "Ana", AgentToken = "t", IsInformed = true };
            db.Employees.Add(emp);
            db.SaveChanges();
            AddSession(db, emp.Id, "old", "", now.AddDays(-31), TimeSpan.FromMinutes(1));
            AddSession(db, emp.Id, "new", "", now.AddDays(-29), TimeSpan.FromMinutes(1));
            File.WriteAllBytes(Path.Combine(root, "screenshots", "old.jpg"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(root, "screenshots", "new.jpg"), new byte[] { 1 });
            db.Screenshots.Add(new Screenshot { EmployeeId = emp.Id, TakenUtc = now.AddDays(-31), FilePath = Path.Combine("screenshots", "old.jpg") });
            db.Screenshots.Add(new Screenshot { EmployeeId = emp.Id, TakenUtc = now.AddDays(-29), FilePath = Path.Combine("screenshots", "new.jpg") });
            db.SaveChanges();

            await RetentionJob.PurgeAsync(db, now, root);

            Assert.Equal("new", db.Sessions.Single().ProcessName);
            Assert.Equal(Path.Combine("screenshots", "new.jpg"), db.Screenshots.Single().FilePath);
            Assert.False(File.Exists(Path.Combine(root, "screenshots", "old.jpg")));
            Assert.True(File.Exists(Path.Combine(root, "screenshots", "new.jpg")));
        }
        finally { Directory.Delete(root, true); }
    }
}

