using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Monitorizare.Server.Api;
using Monitorizare.Server.Data;
using Monitorizare.Server.Jobs;
using Monitorizare.Server.Reports;

var builder = WebApplication.CreateBuilder(args);

var storageRoot = AgentEndpoints.StorageRoot(builder.Configuration);
Directory.CreateDirectory(storageRoot);
builder.Services.AddDbContext<AppDb>(o => o.UseSqlite(
    builder.Configuration.GetConnectionString("Db") ?? $"Data Source={Path.Combine(storageRoot, "monitorizare.db")}"));

builder.Services.AddScoped<ReportService>();
if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<RetentionJob>();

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
    scope.ServiceProvider.GetRequiredService<AppDb>().Database.EnsureCreated();

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapAgentApi();
app.MapRazorPages();

app.Run();

public partial class Program;
