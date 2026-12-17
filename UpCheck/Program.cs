using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using UpCheck.Data;
using UpCheck.Models;
using UpCheck.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<UpCheckDb>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=upcheck.db"));

builder.Services.AddHttpClient<SiteChecker>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("UpCheck/1.0");
});

builder.Services.AddHttpClient<AlertService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddHostedService<MonitorWorker>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("check", limiter =>
    {
        limiter.PermitLimit = 15;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UpCheckDb>();
    db.Database.EnsureCreated();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

app.MapGet("/api/ping", () => "pong");

app.MapGet("/api/check", async (string url, SiteChecker checker, CancellationToken ct) =>
{
    var (isValid, uri, error) = await UrlValidator.ValidatePublicUrlAsync(url, ct);
    if (!isValid || uri is null)
        return Results.BadRequest(new { error });

    var result = await checker.CheckAsync(uri, ct);
    return Results.Ok(result);
}).RequireRateLimiting("check");

app.MapGet("/api/sites", async (UpCheckDb db, CancellationToken ct) =>
{
    var sites = await db.Sites
        .Include(s => s.Checks)
        .OrderBy(s => s.AddedAt)
        .ToListAsync(ct);

    var summary = sites.Select(s =>
    {
        var ordered = s.Checks.OrderByDescending(c => c.CheckedAt).ToList();
        var latest = ordered.FirstOrDefault();
        var total = ordered.Count;
        var uptime = total == 0 ? 0 : Math.Round(ordered.Count(c => c.IsUp) * 100.0 / total, 1);

        return new
        {
            id = s.Id,
            url = s.Url,
            totalChecks = total,
            uptimePercent = uptime,
            latest = latest is null ? null : new
            {
                latest.IsUp,
                latest.StatusCode,
                latest.Reason,
                latest.LatencyMs,
                latest.IsSlow,
                latest.CheckedAt
            }
        };
    });

    return Results.Ok(summary);
});

app.MapPost("/api/sites", async (AddSiteRequest request, UpCheckDb db, SiteChecker checker, CancellationToken ct) =>
{
    var (isValid, uri, error) = await UrlValidator.ValidatePublicUrlAsync(request.Url, ct);
    if (!isValid || uri is null)
        return Results.BadRequest(new { error });

    var normalized = uri.ToString();
    if (await db.Sites.AnyAsync(s => s.Url == normalized, ct))
        return Results.Conflict(new { error = "This URL is already being monitored." });

    var site = new MonitoredSite { Url = normalized };
    db.Sites.Add(site);
    await db.SaveChangesAsync(ct);

    var first = await checker.CheckAsync(uri, ct);
    db.Checks.Add(new CheckRecord
    {
        MonitoredSiteId = site.Id,
        IsUp = first.IsUp,
        StatusCode = first.StatusCode,
        Reason = first.Reason,
        LatencyMs = first.LatencyMs,
        IsSlow = first.IsSlow,
        CheckedAt = first.CheckedAt
    });
    await db.SaveChangesAsync(ct);

    return Results.Created($"/api/sites/{site.Id}", new { site.Id, site.Url, first });
}).RequireRateLimiting("check");

app.MapDelete("/api/sites/{id:int}", async (int id, UpCheckDb db, CancellationToken ct) =>
{
    var site = await db.Sites.FindAsync([id], ct);
    if (site is null)
        return Results.NotFound();

    db.Sites.Remove(site);
    await db.SaveChangesAsync(ct);
    return Results.NoContent();
});

app.Run();

record AddSiteRequest(string Url);
