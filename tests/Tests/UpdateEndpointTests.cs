using System.Net;
using System.Net.Http.Json;
using Monitorizare.Server.Data;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class UpdateEndpointTests
{
    [Fact]
    public async Task Manifest_NoPackage_Returns204()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", informed: true);
        var r = await s.AgentClient(e.AgentToken).GetAsync("/api/agent/update/manifest");
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
    }

    [Fact]
    public async Task Manifest_AfterUpload_ReturnsLatest()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", informed: true);
        s.WithDb(db =>
        {
            db.AgentPackages.Add(new AgentPackage { Version = "1.0.0", Sha256 = "h", SignatureB64 = "sig", FilePath = "x", UploadedUtc = DateTime.UtcNow });
            return db.SaveChanges();
        });
        var m = await s.AgentClient(e.AgentToken).GetFromJsonAsync<UpdateManifestDto>("/api/agent/update/manifest");
        Assert.Equal("1.0.0", m!.Version);
    }

    [Fact]
    public async Task Package_UnknownVersion_Returns404()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", informed: true);
        var r = await s.AgentClient(e.AgentToken).GetAsync("/api/agent/update/package?version=9.9.9");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task UpdateEndpoints_UninformedAgent_NotForbidden()
    {
        // install-agent.ps1 cere manifestul + pachetul imediat după înscriere, cu agentul ÎNCĂ neinformat.
        // Descărcarea unui pachet semnat nu expune date despre angajat, deci nu trebuie blocată de poarta GDPR.
        using var s = new TestServer();
        var e = s.AddEmployee("PC nou", informed: false);
        var c = s.AgentClient(e.AgentToken);

        var manifest = await c.GetAsync("/api/agent/update/manifest");
        Assert.Equal(HttpStatusCode.NoContent, manifest.StatusCode); // fără pachet → 204, NU 403

        var pkg = await c.GetAsync("/api/agent/update/package?version=9.9.9");
        Assert.Equal(HttpStatusCode.NotFound, pkg.StatusCode); // versiune lipsă → 404, NU 403

        // Colectarea de date rămâne interzisă până la informare (poarta GDPR e păstrată).
        var cfg = await c.GetAsync("/api/agent/config");
        Assert.Equal(HttpStatusCode.Forbidden, cfg.StatusCode);
    }

    [Fact]
    public async Task AgentVersionHeader_IsRecorded()
    {
        using var s = new TestServer();
        var e = s.AddEmployee("A", informed: true);
        var c = s.AgentClient(e.AgentToken);
        c.DefaultRequestHeaders.Remove("X-Agent-Version");
        c.DefaultRequestHeaders.Add("X-Agent-Version", "1.4.0");
        await c.PostAsJsonAsync("/api/agent/activity", Array.Empty<ActivityDto>());
        var ver = s.WithDb(db => db.Employees.Single(x => x.Id == e.Id).AgentVersion);
        Assert.Equal("1.4.0", ver);
    }
}

