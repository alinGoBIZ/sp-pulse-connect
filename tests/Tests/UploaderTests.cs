using System.Net;
using Monitorizare.Agent;
using Monitorizare.Agent.Upload;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class UploaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mon-agent-" + Guid.NewGuid().ToString("N")[..8]);
    private string QueueFile => Path.Combine(_dir, "queue.json");

    public UploaderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    private static ActivityDto Dto() => new(Guid.NewGuid(), "EXCEL", "Ședință.xlsx", DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow, false);

    private class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private static HttpClient Client(HttpMessageHandler h) => new(h) { BaseAddress = new Uri("http://server.test/") };

    [Fact]
    public void Queue_SurvivesRestart()
    {
        var items = new[] { Dto(), Dto() };
        new OfflineQueue(QueueFile).Enqueue(items);
        var reopened = new OfflineQueue(QueueFile);
        Assert.Equal(items, reopened.Peek(10));
    }

    [Fact]
    public void Queue_CorruptFile_StartsEmpty_AndDeletesPersonalData()
    {
        File.WriteAllText(QueueFile, "{ nu e json");
        var q = new OfflineQueue(QueueFile);
        Assert.Empty(q.Peek(10));
        Assert.False(File.Exists(QueueFile));
        Assert.Empty(Directory.GetFiles(_dir, "queue.json.corrupt-*"));

        // Coada rămâne funcțională pentru datele noi, fără copia veche coruptă.
        var entry = Dto();
        q.Enqueue(new[] { entry });
        Assert.Equal(entry, Assert.Single(new OfflineQueue(QueueFile).Peek(10)));
    }

    [Fact]
    public async Task Flush_Success_RemovesFromQueue()
    {
        var q = new OfflineQueue(QueueFile);
        q.Enqueue(new[] { Dto(), Dto() });
        var h = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"accepted\":2}") });

        var status = await new Uploader(Client(h), q, "tok").FlushAsync();

        Assert.Equal(UploadStatus.Ok, status);
        Assert.Empty(q.Peek(10));
        Assert.Empty(new OfflineQueue(QueueFile).Peek(10));
    }

    [Fact]
    public async Task Flush_SendsBearerToken()
    {
        var q = new OfflineQueue(QueueFile);
        q.Enqueue(new[] { Dto() });
        string? auth = null;
        var h = new FakeHandler(r => { auth = r.Headers.Authorization?.ToString(); return new HttpResponseMessage(HttpStatusCode.OK); });
        await new Uploader(Client(h), q, "tok123").FlushAsync();
        Assert.Equal("Bearer tok123", auth);
    }

    [Fact]
    public async Task Flush_ServerDown_KeepsQueue_ReturnsOffline()
    {
        var q = new OfflineQueue(QueueFile);
        q.Enqueue(new[] { Dto() });
        var h = new FakeHandler(_ => throw new HttpRequestException("conexiune refuzată"));

        Assert.Equal(UploadStatus.Offline, await new Uploader(Client(h), q, "tok").FlushAsync());
        Assert.Single(q.Peek(10));
    }

    [Fact]
    public async Task Flush_403_KeepsQueue_ReturnsNotAuthorized()
    {
        var q = new OfflineQueue(QueueFile);
        q.Enqueue(new[] { Dto() });
        var h = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        Assert.Equal(UploadStatus.NotAuthorized, await new Uploader(Client(h), q, "tok").FlushAsync());
        Assert.Single(q.Peek(10));
    }

    [Fact]
    public async Task Flush_SendsInBatchesOf500()
    {
        var q = new OfflineQueue(QueueFile);
        q.Enqueue(Enumerable.Range(0, 1200).Select(_ => Dto()));
        var h = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        await new Uploader(Client(h), q, "tok").FlushAsync();

        Assert.Equal(3, h.Calls);
        Assert.Empty(q.Peek(10));
    }

    [Theory]
    [InlineData(UploadStatus.Ok, "SP Pulse Connect — activ")]
    [InlineData(UploadStatus.Offline, "SP Pulse Connect — oprit, server indisponibil")]
    [InlineData(UploadStatus.NotAuthorized, "SP Pulse Connect — inactiv, contactați managerul")]
    public void StatusText_ForEachUploadStatus(UploadStatus s, string expected) =>
        Assert.Equal(expected, TrayApp.StatusText(s));
}

