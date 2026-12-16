using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class UpdatesPageTests
{
    private static async Task<HttpResponseMessage> UploadAsync(TestServer s, HttpClient c, byte[] zip, UpdateManifestDto m)
    {
        var token = TestServer.TokenFrom(await c.GetStringAsync("/Updates"));
        var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        var zc = new ByteArrayContent(zip); zc.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        form.Add(zc, "zip", "agent.zip");
        var mc = new ByteArrayContent(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(m)));
        mc.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        form.Add(mc, "manifest", "manifest.json");
        return await c.PostAsync("/Updates", form);
    }

    [Fact]
    public async Task Upload_ValidPackage_AppearsAsLatest()
    {
        using var s = new TestServer();
        var c = await s.LoggedInAsync();
        var (zip, m) = TestPackages.Signed("1.0.0");
        var resp = await UploadAsync(s, c, zip, m);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, resp.StatusCode); // RedirectToPage după upload
        var html = await c.GetStringAsync("/Updates");
        Assert.Contains("1.0.0", html);
        Assert.Single(s.WithDb(db => db.AgentPackages.ToList()));
    }

    [Fact]
    public async Task Upload_BadSignature_ShowsErrorNoStore()
    {
        using var s = new TestServer();
        var c = await s.LoggedInAsync();
        var (zip, m) = TestPackages.Signed("1.0.0");
        zip[0] ^= 0xFF; // strică pachetul → semnătura nu mai corespunde
        await UploadAsync(s, c, zip, m);
        Assert.Empty(s.WithDb(db => db.AgentPackages.ToList()));
    }
}
