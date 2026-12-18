using System.Net;
using System.Net.Http.Json;
using Monitorizare.Shared;
using Monitorizare.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace Monitorizare.Tests;

public class PrivacyTests
{
    [Fact]
    public async Task LegacyKeystrokesAreNeverAccepted()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", true);
        var response = await s.AgentClient(e.AgentToken).PostAsJsonAsync("/api/agent/keys", new[] { new { Text = "test" } });
        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
    }

    [Fact]
    public async Task OldAgentCannotCollect()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", true);
        var client = s.AgentClient(e.AgentToken);
        client.DefaultRequestHeaders.Remove("X-Agent-Version");
        client.DefaultRequestHeaders.Add("X-Agent-Version", "1.0.0");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/agent/config")).StatusCode);
    }

    [Fact]
    public void SchemaRemovesLegacyKeys()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        db.Database.ExecuteSqlRaw("CREATE TABLE Keystrokes (Text TEXT)");
        db.Database.ExecuteSqlRaw("INSERT INTO Keystrokes VALUES ('test')");
        SchemaEnsurer.Ensure(db);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name='Keystrokes'";
        Assert.Equal(0L, (long)cmd.ExecuteScalar()!);
    }

    [Theory]
    [InlineData(2026, 12, 16, 8, true)]
    [InlineData(2026, 12, 16, 20, false)]
    [InlineData(2026, 12, 19, 8, false)]
    public void CollectionLimitedToSchedule(int y,int m,int d,int h,bool expected)
        => Assert.Equal(expected, new AgentConfigDto(false,10,300).IsWithinWorkSchedule(new DateTime(y,m,d,h,0,0,DateTimeKind.Utc)));
}
