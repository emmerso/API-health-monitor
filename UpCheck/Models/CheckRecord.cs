namespace UpCheck.Models;

public class CheckRecord
{
    public int Id { get; set; }
    public int MonitoredSiteId { get; set; }
    public bool IsUp { get; set; }
    public int StatusCode { get; set; }
    public string Reason { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public bool IsSlow { get; set; }
    public DateTime CheckedAt { get; set; }
}
