using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monitorizare.Server.Data;

namespace Monitorizare.Tests;

/// <summary>Server de test cu SQLite în memorie și un folder temporar pentru capturi.</summary>
public class TestServer : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "mon-test-" + Guid.NewGuid().ToString("N")[..8]);

    public TestServer() => _conn.Open();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Storage:Root", StorageRoot);
        // Admin de test: utilizator "admin", parolă "parola-test".
        builder.UseSetting("Admin:User", "admin");
        builder.UseSetting("Admin:PasswordHash", Monitorizare.Server.Auth.AdminAuth.HashPassword("parola-test"));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDb>>();
            services.AddDbContext<AppDb>(o => o.UseSqlite(_conn));
            // UpdateService cu cheia publică de test, ca pagina de upload să accepte pachetele semnate în teste.
            services.AddScoped<Monitorizare.Server.Updates.UpdateService>(sp => new Monitorizare.Server.Updates.UpdateService(
                sp.GetRequiredService<AppDb>(),
                sp.GetRequiredService<IConfiguration>(),
                () => Monitorizare.Shared.PackageSigning.LoadPublicKeyPem(TestPackages.PublicPem)));
        });
    }

    public T WithDb<T>(Func<AppDb, T> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        db.Database.EnsureCreated();
        return action(db);
    }

    public Employee AddEmployee(string name, bool informed, string? token = null) => WithDb(db =>
    {
        var e = new Employee { Name = name, AgentToken = token ?? Guid.NewGuid().ToString("N"), IsInformed = informed };
        db.Employees.Add(e);
        db.SaveChanges();
        return e;
    });

    /// <summary>Client autentificat ca managerul admin de test.</summary>
    public async Task<HttpClient> LoggedInAsync()
    {
        var c = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = TokenFrom(await c.GetStringAsync("/Login"));
        await c.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = "admin", ["Password"] = "parola-test", ["__RequestVerificationToken"] = token,
        }));
        return c;
    }

    /// <summary>POST de formular cu tokenul antiforgery preluat din <paramref name="tokenPage"/> (sau din url).</summary>
    public async Task<HttpResponseMessage> PostFormAsync(HttpClient c, string url, Dictionary<string, string> fields, string? tokenPage = null)
    {
        fields["__RequestVerificationToken"] = TokenFrom(await c.GetStringAsync(tokenPage ?? url));
        return await c.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    public static string TokenFrom(string html) =>
        System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    public HttpClient AgentClient(string token)
    {
        var c = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        c.DefaultRequestHeaders.Authorization = new("Bearer", token);
        c.DefaultRequestHeaders.Add("X-Agent-Version", "1.1.0");
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _conn.Dispose();
        if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, true);
    }
}

