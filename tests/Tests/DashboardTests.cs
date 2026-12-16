using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Monitorizare.Server.Data;

namespace Monitorizare.Tests;

public class DashboardTests : IDisposable
{
    private readonly TestServer _server = new();
    public void Dispose() => _server.Dispose();

    private HttpClient Browser() => _server.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> AntiforgeryToken(HttpClient c, string url)
    {
        var html = await c.GetStringAsync(url);
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostForm(HttpClient c, string url, Dictionary<string, string> fields, string? pageForToken = null)
    {
        fields["__RequestVerificationToken"] = await AntiforgeryToken(c, pageForToken ?? url);
        return await c.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    private async Task<HttpClient> LoggedIn()
    {
        var c = Browser();
        var res = await PostForm(c, "/Login", new() { ["UserName"] = "admin", ["Password"] = "parola-test" });
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        return c;
    }

    [Fact]
    public async Task Dashboard_RequiresLogin()
    {
        var res = await Browser().GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Login", res.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Login_WrongPassword_Fails()
    {
        var c = Browser();
        var res = await PostForm(c, "/Login", new() { ["UserName"] = "admin", ["Password"] = "gresit" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("Utilizator sau parolă greșită", WebUtility.HtmlDecode(await res.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Login_WithAdminFromConfig_Succeeds()
    {
        var c = await LoggedIn();
        var res = await c.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task NewEmployee_IsNotInformed_AndHasToken()
    {
        var c = await LoggedIn();
        await PostForm(c, "/Employees?handler=Add", new() { ["NewName"] = "Maria Popescu" }, "/Employees");

        var emp = _server.WithDb(db => db.Employees.Single());
        Assert.Equal("Maria Popescu", emp.Name);
        Assert.False(emp.IsInformed);
        Assert.Equal(43, emp.AgentToken.Length); // 32 octeți în Base64Url
    }

    [Fact]
    public async Task MarkInformed_SetsInformedAt()
    {
        var emp = _server.AddEmployee("Ion", informed: false);
        var c = await LoggedIn();
        await PostForm(c, $"/Employees?handler=Informed&id={emp.Id}", new(), "/Employees");

        var saved = _server.WithDb(db => db.Employees.Single());
        Assert.True(saved.IsInformed);
        Assert.NotNull(saved.InformedAtUtc);
    }

    [Fact]
    public async Task EmployeePage_ShowsDayChart()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        _server.WithDb(db =>
        {
            db.Sessions.Add(new ActivitySession { EmployeeId = emp.Id, ClientSessionId = Guid.NewGuid(), ProcessName = "EXCEL", WindowTitle = "buget", StartUtc = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc), EndUtc = new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc) });
            return db.SaveChanges();
        });
        var c = await LoggedIn();
        var html = await c.GetStringAsync($"/Employee?id={emp.Id}&day=2026-12-16");
        Assert.Contains("EXCEL", html);
        Assert.Contains("<canvas", html);
    }

    [Fact]
    public async Task Export_ReturnsCsvWithHeader()
    {
        var emp = _server.AddEmployee("Ana", informed: true);
        var c = await LoggedIn();
        var res = await c.GetAsync($"/Export?employeeId={emp.Id}&from=2026-12-14&to=2026-12-16");
        res.EnsureSuccessStatusCode();
        Assert.Equal("text/csv", res.Content.Headers.ContentType!.MediaType);
        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Data;Activ (ore);Inactiv (ore);Productiv (ore);Scor", lines[0]);
        Assert.Equal(4, lines.Length); // antet + 3 zile
    }

    [Fact]
    public async Task Export_RequiresLogin()
    {
        var res = await Browser().GetAsync("/Export?employeeId=1&from=2026-12-14&to=2026-12-16");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
    }
}
