using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Api;
using Monitorizare.Server.Data;
using Monitorizare.Server.Jobs;
using Monitorizare.Server.Reports;

// Utilitar: `Server hash-password <parolă>` afișează hash-ul pentru Admin:PasswordHash.
if (args is ["hash-password", var plain])
{
    Console.WriteLine(Monitorizare.Server.Auth.AdminAuth.HashPassword(plain));
    return;
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // Ca serviciu Windows, directorul curent e System32: pornim din folderul aplicației.
    ContentRootPath = Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});
builder.Host.UseWindowsService(o => o.ServiceName = "SPPulseConnect");

var storageRoot = AgentEndpoints.StorageRoot(builder.Configuration);
Directory.CreateDirectory(storageRoot);
builder.Services.AddDbContext<AppDb>(o => o.UseSqlite(
    builder.Configuration.GetConnectionString("Db") ?? $"Data Source={Path.Combine(storageRoot, "sp-pulse-connect.db")}"));

builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<Monitorizare.Server.Alerts.AlertService>();
builder.Services.AddScoped<Monitorizare.Server.Updates.UpdateService>();
if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<RetentionJob>();

// Limitează încercările de înscriere (anti brute-force pe codul secret): 10/minut per IP.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("enroll", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Login";
        o.ExpireTimeSpan = TimeSpan.FromHours(12);
    });
builder.Services.AddAuthorization();
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Login");
    o.Conventions.AllowAnonymousToPage("/Error");
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    db.Database.EnsureCreated();
    SchemaEnsurer.Ensure(db); // aduce o bază existentă la schema curentă (coloane/tabele noi)
    if (app.Environment.IsDevelopment() && args.Contains("--seed-demo")) DemoData.Seed(db);
}

// Pe Linux rulăm în spatele unui reverse-proxy (Caddy/Nginx) care termină TLS și redirecționează
// HTTP→HTTPS la margine. Atunci Kestrel ascultă doar HTTP pe localhost, deci NU redirecționăm noi către
// HTTPS (ar trimite către https://127.0.0.1) — doar onorăm X-Forwarded-Proto. Setați "ReverseProxy": true.
var behindProxy = app.Configuration.GetValue<bool>("ReverseProxy");
var isDevOrTest = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing");

if (behindProxy)
    app.UseForwardedHeaders(new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
    {
        // Doar proxy-ul local (loopback, de încredere implicit) poate ajunge la Kestrel.
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                         | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
    });

if (!isDevOrTest)
{
    app.UseExceptionHandler("/Error");
    if (!behindProxy)
    {
        app.UseHsts();
        app.UseHttpsRedirection();
    }
}

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAgentApi();
app.MapRazorPages();

app.Run();

public partial class Program;
