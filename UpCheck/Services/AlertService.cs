using System.Net.Http.Json;

namespace UpCheck.Services;

public class AlertService(HttpClient client, IConfiguration config, ILogger<AlertService> logger)
{
    public async Task SendStatusChangeAsync(
        string url,
        bool isUp,
        int statusCode,
        string reason,
        long latencyMs,
        CancellationToken ct = default)
    {
        var label = isUp ? "RECOVERED (UP)" : "ALERT (DOWN)";
        var message = $"[UpCheck] {label}: {url} — HTTP {statusCode} ({reason}) in {latencyMs} ms";

        var webhookUrl = config["Alerts:WebhookUrl"];
        if (string.IsNullOrWhiteSpace(webhookUrl))
        {
            logger.LogWarning("No webhook configured. {Message}", message);
            return;
        }

        try
        {
            using var response = await client.PostAsJsonAsync(
                webhookUrl,
                new { content = message, text = message },
                ct);

            if (!response.IsSuccessStatusCode)
                logger.LogWarning("Webhook returned HTTP {Status} for {Url}", (int)response.StatusCode, url);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "Failed to deliver webhook alert for {Url}", url);
        }
    }
}
