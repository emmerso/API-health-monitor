namespace UpCheck.Models;

public record CheckResult(
    string Url,
    bool IsUp,
    int StatusCode,
    string Reason,
    long LatencyMs,
    bool IsSlow,
    DateTime CheckedAt
);
