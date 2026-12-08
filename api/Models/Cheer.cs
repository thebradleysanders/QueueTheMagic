namespace XlightsQueue.Models;

/// <summary>One audience cheer, kept so the admin can see cheers per day. Anonymous: only the time is stored.</summary>
public class Cheer {
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
