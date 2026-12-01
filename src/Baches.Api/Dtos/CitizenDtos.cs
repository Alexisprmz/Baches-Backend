namespace Baches.Api.Dtos;

public record CitizenRegisterRequest(
    string FullName,
    string Email,
    string Password,
    string? Phone,
    string? Colonia = null);

public record CitizenLoginRequest(string Email, string Password);

public record VerifyCodeRequest(string Email, string Code);

public record ResendCodeRequest(string Email);

public record CitizenDto(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    string? Colonia = null,
    bool IsVerified = true);

public record CitizenLoginResponse(
    string Token,
    DateTime ExpiresAt,
    CitizenDto Citizen,
    string? Message = null);

public record CitizenReportListItemDto(
    Guid Id,
    string Description,
    double Latitude,
    double Longitude,
    string? Address,
    string? PhotoUrl,
    string Status,
    string Urgency,
    string Jurisdiction,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? Folio = null,
    string? DamageType = null,
    string? AssignedCrew = null,
    int ProgressStep = 1,
    string? EstimatedTime = null,
    double? Rating = null);

public record CitizenReportHistoryDto(
    string Status,
    string Text,
    DateTime CreatedAt);

public record CitizenReportDetailDto(
    Guid Id,
    string Description,
    double Latitude,
    double Longitude,
    string? Address,
    string? PhotoUrl,
    string Status,
    string Urgency,
    string Jurisdiction,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<CitizenReportHistoryDto> History,
    string? Folio = null,
    string? DamageType = null,
    string? AssignedCrew = null,
    int ProgressStep = 1,
    string? EstimatedTime = null,
    double? Rating = null,
    string? References = null);

public class CreateCitizenReportRequest
{
    public string Description { get; set; } = string.Empty;
    public string? DamageType { get; set; }
    public string? References { get; set; }
    public string? Address { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? Urgency { get; set; }
    public string? Jurisdiction { get; set; }
    public IFormFile? Photo { get; set; }
}
