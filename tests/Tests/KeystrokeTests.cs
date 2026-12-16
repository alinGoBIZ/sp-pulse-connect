using System.Net;
using System.Net.Http.Json;
using Monitorizare.Agent.Tracking;
using Monitorizare.Server.Data;
using Monitorizare.Server.Jobs;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class KeystrokeTests
{
    private static readonly string[] Excluded = { "KeePass", "1Password", "Bitwarden" };
    private static readonly DateTime T = new(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Buffer_GroupsByWindow()
    {
        var win = ("WINWORD", "Raport.docx - Word");
        var buf = new KeystrokeBuffer(() => win, Excluded);
        buf.Append('b', T); buf.Append('u', T); buf.Append('n', T);

        win = ("chrome", "Gmail - Chrome");
        buf.Append('x', T);

        var segs = buf.Drain();
        Assert.Equal(2, segs.Count);
        Assert.Equal("bun", segs[0].Text);
        Assert.Equal("WINWORD", segs[0].ProcessName);
        Assert.Equal("x", segs[1].Text);
        Assert.Equal("chrome", segs[1].ProcessName);
    }

    [Fact]
    public void Buffer_ExcludedProcess_Suppressed()
    {
        var win = ("KeePass", "KeePass - Baza mea");
        var buf = new KeystrokeBuffer(() => win, Excluded);
        buf.Append('s', T); buf.Append('e', T); buf.Append('c', T);

        Assert.Empty(buf.Drain());
    }

    [Fact]
    public void Buffer_BankTitle_Suppressed()
    {
        var win = ("chrome", "ING Home Bank - Chrome");
        var buf = new KeystrokeBuffer(() => win, Excluded);
        buf.Append('1', T); buf.Append('2', T);

        Assert.Empty(buf.Drain());
    }

    [Fact]
    public void Buffer_WindowChange_FlushesSegment()
    {
        var win = ("notepad", "a.txt - Notepad");
        var buf = new KeystrokeBuffer(() => win, Excluded);
        buf.Append('a', T);
        win = ("notepad", "b.txt - Notepad"); // alt titlu → segment nou
        buf.Append('b', T);

        var segs = buf.Drain();
        Assert.Equal(2, segs.Count);
        Assert.Equal("a.txt - Notepad", segs[0].WindowTitle);
        Assert.Equal("b.txt - Notepad", segs[1].WindowTitle);
    }

    [Fact]
    public async Task Keys_NotInformed_403_KeepsQueue()
    {
        using var server = new TestServer();
        var emp = server.AddEmployee("Ion", informed: false);
        var batch = new[] { new KeystrokeDto(Guid.NewGuid(), "WINWORD", "doc", "secret", T, T) };

        var res = await server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/keys", batch);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal(0, server.WithDb(db => db.Keystrokes.Count())); // nimic salvat → agentul păstrează coada
    }

    [Fact]
    public async Task Keys_Informed_Stored_AndDeduped()
    {
        using var server = new TestServer();
        var emp = server.AddEmployee("Ana", informed: true);
        server.WithDb(db => { db.Settings.Single().KeystrokesEnabled = true; return db.SaveChanges(); });
        var batch = new[] { new KeystrokeDto(Guid.NewGuid(), "WINWORD", "doc", "salut", T, T) };
        var client = server.AgentClient(emp.AgentToken);

        (await client.PostAsJsonAsync("/api/agent/keys", batch)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/agent/keys", batch)).EnsureSuccessStatusCode(); // același ClientId

        Assert.Equal(1, server.WithDb(db => db.Keystrokes.Count()));
        Assert.Equal("salut", server.WithDb(db => db.Keystrokes.Single().Text));
    }

    [Fact]
    public async Task Retention_PurgesKeystrokes()
    {
        var (db, conn) = TestDb.Create();
        using var _ = conn;
        var now = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);
        db.Keystrokes.AddRange(
            new Keystroke { EmployeeId = 1, ClientId = Guid.NewGuid(), Text = "vechi", StartUtc = now.AddDays(-100), EndUtc = now.AddDays(-100) },
            new Keystroke { EmployeeId = 1, ClientId = Guid.NewGuid(), Text = "nou", StartUtc = now.AddDays(-1), EndUtc = now.AddDays(-1) });
        db.SaveChanges();

        await RetentionJob.PurgeAsync(db, now, Path.GetTempPath());

        Assert.Equal("nou", db.Keystrokes.Single().Text);
    }
}
