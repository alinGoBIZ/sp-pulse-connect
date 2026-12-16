using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Data;

namespace Monitorizare.Tests;

public static class TestDb
{
    /// <summary>Creează o bază SQLite în memorie; conexiunea trebuie ținută deschisă cât trăiește testul.</summary>
    public static (AppDb Db, SqliteConnection Conn) Create()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();
        return (db, conn);
    }
}

public class DbTests
{
    [Fact]
    public void ClientSessionId_IsUnique()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var emp = new Employee { Name = "Ana", AgentToken = "t1", IsInformed = true };
        db.Employees.Add(emp);
        db.SaveChanges();

        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        db.Sessions.Add(new ActivitySession { EmployeeId = emp.Id, ClientSessionId = id, ProcessName = "excel", WindowTitle = "a", StartUtc = now, EndUtc = now.AddSeconds(5) });
        db.Sessions.Add(new ActivitySession { EmployeeId = emp.Id, ClientSessionId = id, ProcessName = "excel", WindowTitle = "b", StartUtc = now, EndUtc = now.AddSeconds(5) });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }
}
