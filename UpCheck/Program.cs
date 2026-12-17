using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("upcheck", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("UpCheck/1.0");
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/ping", () => "pong");

app.MapGet("/api/check", async (string url, IHttpClientFactory factory) =>
{
    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
    {
        return Results.BadRequest(new { error = "Enter a valid http:// or https:// URL." });
    }

    var client = factory.CreateClient("upcheck");
    var sw = Stopwatch.StartNew();

    try
    {
        using var response = await client.GetAsync(uri);
        sw.Stop();

        return Results.Ok(new
        {
            url = uri.ToString(),
            isUp = response.IsSuccessStatusCode,
            statusCode = (int)response.StatusCode,
            reason = response.ReasonPhrase,
            latencyMs = sw.ElapsedMilliseconds,
            isSlow = sw.ElapsedMilliseconds > 500,
            checkedAt = DateTime.UtcNow
        });
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
        sw.Stop();
        return Results.Ok(new
        {
            url = uri.ToString(),
            isUp = false,
            statusCode = 0,
            reason = ex is TaskCanceledException ? "Timed out (5s)" : "Unreachable",
            latencyMs = sw.ElapsedMilliseconds,
            isSlow = false,
            checkedAt = DateTime.UtcNow
        });
    }
});

app.Run();
