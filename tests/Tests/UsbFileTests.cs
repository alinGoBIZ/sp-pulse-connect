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
    public void PathFromTitle_Word_ReturnsDoc()
    {
        Assert.Equal("Ofertă client.docx", FileExtractor.PathFromTitle("WINWORD", "Ofertă client.docx - Word"));
    }

    [Fact]
    public void PathFromTitle_PlainWindow_ReturnsNull()
    {
        Assert.Null(FileExtractor.PathFromTitle("chrome", "YouTube - Google Chrome"));
        Assert.Null(FileExtractor.PathFromTitle("EXCEL", "Registru nou")); // fără extensie
    }

    [Fact]
    public async Task Usb_Stored_AndDeduped()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var id = Guid.NewGuid();
        var batch = new[] { new UsbEventDto(id, "conectat", "Kingston DT 16GB", DateTime.UtcNow) };
        var client = _server.AgentClient(emp.AgentToken);

        (await client.PostAsJsonAsync("/api/agent/usb", batch)).EnsureSuccessStatusCode();
        var second = await client.PostAsJsonAsync("/api/agent/usb", batch); // același ClientId
        second.EnsureSuccessStatusCode();

        Assert.Equal(0, (await second.Content.ReadFromJsonAsync<Accepted>())!.accepted);
        Assert.Equal(1, _server.WithDb(db => db.UsbEvents.Count()));
    }

    [Fact]
    public async Task Files_RejectedWhenNotInformed_403()
    {
        var emp = _server.AddEmployee("Ion", informed: false);
        var batch = new[] { new OpenFileDto(Guid.NewGuid(), "Buget.xlsx", DateTime.UtcNow) };

        var res = await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/files", batch);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal(0, _server.WithDb(db => db.OpenFiles.Count()));
    }

    [Fact]
    public async Task Files_Stored_WhenInformed()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var batch = new[] { new OpenFileDto(Guid.NewGuid(), "Buget 2027.xlsx", DateTime.UtcNow) };

        (await _server.AgentClient(emp.AgentToken).PostAsJsonAsync("/api/agent/files", batch)).EnsureSuccessStatusCode();

        Assert.Equal("Buget 2027.xlsx", _server.WithDb(db => db.OpenFiles.Single().Path));
    }
}
