using System.Net;
using System.Net.Http.Json;
using Monitorizare.Agent.Tracking;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class UsbFileTests : IDisposable
{
    private readonly TestServer _server = new();
    public void Dispose() => _server.Dispose();

    private record Accepted(int accepted);

    [Fact]
    public async Task Usb_Stored_AndDeduped()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var id = Guid.NewGuid();
        var workDate = DateTime.UtcNow.Date.AddDays(-1);
        while (workDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) workDate = workDate.AddDays(-1);
        var batch = new[] { new UsbEventDto(id, "conectat", "Kingston DT 16GB", workDate.AddHours(9)) };
        var client = _server.AgentClient(emp.AgentToken);

        (await client.PostAsJsonAsync("/api/agent/usb", batch)).EnsureSuccessStatusCode();
        var second = await client.PostAsJsonAsync("/api/agent/usb", batch); // același ClientId
        second.EnsureSuccessStatusCode();

        Assert.Equal(0, (await second.Content.ReadFromJsonAsync<Accepted>())!.accepted);
        Assert.Equal(1, _server.WithDb(db => db.UsbEvents.Count()));
    }

    [Fact]
    public async Task LegacyFiles_RejectedWhenNotInformed_410()
    {
        var emp = _server.AddEmployee("Ion", informed: false);
        var batch = new[] { new OpenFileDto(Guid.NewGuid(), "Buget.xlsx", DateTime.UtcNow) };

        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/files", batch);

        Assert.Equal(HttpStatusCode.Gone, res.StatusCode);
        Assert.Equal(0, _server.WithDb(db => db.OpenFiles.Count()));
    }

    [Fact]
    public async Task LegacyFiles_RejectedWhenInformed()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var batch = new[] { new OpenFileDto(Guid.NewGuid(), "Buget 2027.xlsx", DateTime.UtcNow) };

        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/files", batch);
        Assert.Equal(HttpStatusCode.Gone, res.StatusCode);
        Assert.Empty(_server.WithDb(db => db.OpenFiles.ToList()));
    }
}

