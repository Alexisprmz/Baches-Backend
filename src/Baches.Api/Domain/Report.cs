using NetTopologySuite.Geometries;

namespace Baches.Api.Domain;

public class Report
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Description { get; set; } = string.Empty;
    public string? DamageType { get; set; }
    public string? References { get; set; }
    public string? AssignedCrew { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public Point Location { get; set; } = null!;
    public string? Address { get; set; }
    public string? PhotoUrl { get; set; }
    public byte[]? PhotoData { get; set; }
    public string? PhotoContentType { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Nuevo;
    public UrgencyLevel Urgency { get; set; } = UrgencyLevel.Media;
    public Jurisdiction Jurisdiction { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Guid? UpdatedByAdminId { get; set; }
    public User? UpdatedByAdmin { get; set; }

    public Guid? ReportedByCitizenId { get; set; }
    public Citizen? ReportedByCitizen { get; set; }

    public ICollection<ReportNote> Notes { get; set; } = new List<ReportNote>();
}
