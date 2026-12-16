using System.Net;
using Monitorizare.Server.Data;

namespace Monitorizare.Tests;

public class DashboardPageTests : IDisposable
{
    private readonly TestServer _server = new();
    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task Dashboard_ShowsLiveSection_AndKpiCards()
    {
        var c = await _server.LoggedInAsync();
        var html = await c.GetStringAsync("/");
        Assert.Contains("Activi acum", html);
        Assert.Contains("Ore active azi", html);
        Assert.Contains("Productivitate medie", html);
        Assert.Contains("Față de săptămâna trecută", html);
    }

    [Fact]
    public async Task Dashboard_ShowsTeamTrendCanvas()
    {
        var c = await _server.LoggedInAsync();
        var html = await c.GetStringAsync("/");
        Assert.Contains("id=\"trend\"", html);
    }

    [Fact]
    public async Task Dashboard_Leaderboard_ListsEmployees()
    {
        _server.AddEmployee("Ana Ionescu", informed: true);
        _server.AddEmployee("Mihai Popa", informed: true);
        var c = await _server.LoggedInAsync();
        var html = await c.GetStringAsync("/");
        Assert.Contains("Ana Ionescu", html);
        Assert.Contains("Mihai Popa", html);
    }

    [Fact]
    public async Task DarkMode_CookieAddsBodyClass()
    {
        var c = _server.CreateClient();
        c.DefaultRequestHeaders.Add("Cookie", "theme=dark");
        var html = await c.GetStringAsync("/Login"); // layout-ul reflectă tema și fără autentificare
        Assert.Contains("theme-dark", html);
    }
}
