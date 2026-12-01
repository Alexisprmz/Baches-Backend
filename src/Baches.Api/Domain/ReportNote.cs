namespace Baches.Api.Domain;

public class ReportNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public Report Report { get; set; } = null!;

    public Guid AdminId { get; set; }
    public User Admin { get; set; } = null!;

    public string Text { get; set; } = string.Empty;
    public ReportStatus? StatusAtTime { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
