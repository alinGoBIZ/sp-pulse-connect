using System.Net;
using System.Net.Http.Json;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class AgentApiTests : IDisposable
{
    private readonly TestServer _server = new();
    public void Dispose() => _server.Dispose();

    private static DateTime RecentWorkTime()
    {
        var date = DateTime.UtcNow.Date.AddDays(-1);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(-1);
        return date.AddHours(9);
    }

    private static ActivityDto Dto(string title = "Raport.xlsx - Excel", int seconds = 60) =>
        new(Guid.NewGuid(), "EXCEL", title, RecentWorkTime(),
            RecentWorkTime().AddSeconds(seconds), false);

    private record Accepted(int accepted);

    [Fact]
    public async Task UnknownToken_Returns401()
    {
        var res = await _server.AgentClient("nu-exista").PostAsJsonAsync("/api/agent/activity", new[] { Dto() });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task NotInformedEmployee_Returns403()
    {
        var emp = _server.AddEmployee("Ion", informed: false);
        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/activity", new[] { Dto() });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal(0, _server.WithDb(db => db.Sessions.Count()));
    }

    [Fact]
    public async Task ValidBatch_SavesSessions()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/activity", new[] { Dto(), Dto() });
        res.EnsureSuccessStatusCode();
        Assert.Equal(2, (await res.Content.ReadFromJsonAsync<Accepted>())!.accepted);
        Assert.Equal(2, _server.WithDb(db => db.Sessions.Count(s => s.EmployeeId == emp.Id)));
    }

    [Fact]
    public async Task DuplicateBatch_IsIgnored()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var batch = new[] { Dto(), Dto() };
        var client = _server.AgentClient(emp.AgentToken);
        (await client.PostAsJsonAsync("/api/agent/activity", batch)).EnsureSuccessStatusCode();
        var second = await client.PostAsJsonAsync("/api/agent/activity", batch);
        second.EnsureSuccessStatusCode();
        Assert.Equal(0, (await second.Content.ReadFromJsonAsync<Accepted>())!.accepted);
        Assert.Equal(2, _server.WithDb(db => db.Sessions.Count()));
    }

    [Fact]
    public async Task WindowTitle_IsNotStored()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var title = string.Concat(Enumerable.Repeat("Ședință țară ", 100));
        (await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/activity", new[] { Dto(title) })).EnsureSuccessStatusCode();
        var saved = _server.WithDb(db => db.Sessions.Single().WindowTitle);
        Assert.Empty(saved);
    }

    [Fact]
    public async Task EndBeforeStart_Rejected400()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/activity", new[] { Dto(seconds: -5) });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Config_ReturnsDefaults()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var cfg = await _server.AgentClient(emp.AgentToken).GetFromJsonAsync<AgentConfigDto>("/api/agent/config");
        Assert.Equal(new AgentConfigDto(false, 10, 300), cfg);
    }

    [Fact]
    public async Task Screenshot_RejectedWhenDisabled()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var form = new MultipartFormDataContent { { new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "s.jpg" } };
        var res = await _server.AgentClient(emp.AgentToken).PostAsync("/api/agent/screenshot", form);
        Assert.Equal(HttpStatusCode.Gone, res.StatusCode);
    }

    [Fact]
    public async Task Screenshot_AlwaysRejectedEvenWithLegacySetting()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        _server.WithDb(db => { db.Settings.Single().ScreenshotsEnabled = true; return db.SaveChanges(); });
        var form = new MultipartFormDataContent { { new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "s.jpg" } };
        var res = await _server.AgentClient(emp.AgentToken).PostAsync("/api/agent/screenshot", form);
        Assert.Equal(HttpStatusCode.Gone, res.StatusCode);
        Assert.Equal(0, _server.WithDb(db => db.Screenshots.Count()));
    }
}

