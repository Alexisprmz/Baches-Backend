namespace Baches.Api.Dtos;

public record ReportListItemDto(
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
    string? AssignedCrew = null,
    string? CitizenName = null,
    string? CitizenEmail = null,
    string? CitizenPhone = null,
    string? DamageType = null,
    string? References = null);

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record HeatPointDto(Guid Id, double Latitude, double Longitude, string Urgency, string Status);

public record ReportNoteDto(Guid Id, string Text, string? StatusAtTime, string AdminName, DateTime CreatedAt);

public record ReportDetailDto(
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
    string? UpdatedByAdminName,
    IReadOnlyList<ReportNoteDto> Notes,
    string? AssignedCrew = null,
    string? CitizenName = null,
    string? CitizenEmail = null,
    string? CitizenPhone = null,
    string? DamageType = null,
    string? References = null);

public record UpdateStatusRequest(string Status, string? TechnicalNote, string? AssignedCrew = null);

public record UpdateLocationRequest(double Latitude, double Longitude, string? Address);

public record GeocodeResultDto(
    string Address,
    string? Road,
    string? HouseNumber,
    string? Neighbourhood,
    string? City,
    double Latitude,
    double Longitude);

public record GeocodeSearchResultDto(
    string DisplayName,
    double Latitude,
    double Longitude);

public record SummaryDto(int Total, int Nuevos, int EnRevision, int Reparados, int UrgenciaAlta);
