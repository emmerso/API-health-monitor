namespace UpCheck.Models;

public class MonitoredSite
{
    public int Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public List<CheckRecord> Checks { get; set; } = [];
}
