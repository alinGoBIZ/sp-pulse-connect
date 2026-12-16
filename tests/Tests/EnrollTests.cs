using System.Net;
using System.Net.Http.Json;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class EnrollTests
{
    private static void SetSecret(TestServer s, string secret) =>
        s.WithDb(db => { db.Settings.Single().EnrollmentSecret = secret; return db.SaveChanges(); });

    [Fact]
    public async Task Enroll_CorrectSecret_CreatesNotInformedEmployee()
    {
        using var s = new TestServer();
        SetSecret(s, "s3cret");
        var r = await s.CreateClient().PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("s3cret", "PC-01"));
        r.EnsureSuccessStatusCode();
        var body = await r.Content.ReadFromJsonAsync<EnrollResponseDto>();
        Assert.False(string.IsNullOrEmpty(body!.Token));
        var e = s.WithDb(db => db.Employees.Single(x => x.Name == "PC-01"));
        Assert.False(e.IsInformed);
        Assert.Equal(body.Token, e.AgentToken);
    }

    [Fact]
    public async Task Enroll_EmptySecretSetting_AlwaysForbidden()
    {
        using var s = new TestServer(); // EnrollmentSecret implicit ""
        var r = await s.CreateClient().PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("", "X"));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Empty(s.WithDb(db => db.Employees.ToList()));
    }

    [Fact]
    public async Task Enroll_WrongSecret_Forbidden()
    {
        using var s = new TestServer();
        SetSecret(s, "s3cret");
        var r = await s.CreateClient().PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("nope", "X"));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Enroll_TooManyAttempts_RateLimited()
    {
        using var s = new TestServer();
        SetSecret(s, "s3cret");
        var c = s.CreateClient();
        // Primele 10 cereri ajung la handler (cod greșit → 403); a 11-a e respinsă de rate limiter.
        for (var i = 0; i < 10; i++)
        {
            var r = await c.PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("nope", "X"));
            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        }
        var limited = await c.PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("nope", "X"));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task Enroll_BlankMachineName_GetsDefaultName()
    {
        using var s = new TestServer();
        SetSecret(s, "s3cret");
        var r = await s.CreateClient().PostAsJsonAsync("/api/agent/enroll", new EnrollRequestDto("s3cret", "  "));
        r.EnsureSuccessStatusCode();
        Assert.False(string.IsNullOrWhiteSpace(s.WithDb(db => db.Employees.Single().Name)));
    }
}
