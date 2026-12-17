using System.Diagnostics;
using UpCheck.Models;

namespace UpCheck.Services;

public class SiteChecker(HttpClient client)
{
    public async Task<CheckResult> CheckAsync(Uri uri, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            using var response = await client.GetAsync(uri, ct);
            sw.Stop();

            return new CheckResult(
                Url: uri.ToString(),
                IsUp: response.IsSuccessStatusCode,
                StatusCode: (int)response.StatusCode,
                Reason: response.ReasonPhrase ?? "Unknown",
                LatencyMs: sw.ElapsedMilliseconds,
                IsSlow: sw.ElapsedMilliseconds > 500,
                CheckedAt: DateTime.UtcNow
            );
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            sw.Stop();

            return new CheckResult(
                Url: uri.ToString(),
                IsUp: false,
                StatusCode: 0,
                Reason: ex is TaskCanceledException ? "Timed out (5s)" : "Unreachable",
                LatencyMs: sw.ElapsedMilliseconds,
                IsSlow: false,
                CheckedAt: DateTime.UtcNow
            );
        }
    }
}
