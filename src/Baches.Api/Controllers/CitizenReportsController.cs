using System.Security.Claims;
using Baches.Api.Data;
using Baches.Api.Domain;
using Baches.Api.Dtos;
using Baches.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Baches.Api.Controllers;

[ApiController]
[Route("api/citizen/reports")]
[Authorize(Roles = "Ciudadano")]
public class CitizenReportsController : ControllerBase
{
    private const int Srid = 4326;
    private readonly AppDbContext _db;
    private readonly IFileStorage _storage;

    public CitizenReportsController(AppDbContext db, IFileStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    private Guid CurrentCitizenId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<PagedResult<CitizenReportListItemDto>>> GetReports(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var query = _db.Reports
            .AsNoTracking()
            .Where(r => r.ReportedByCitizenId == CurrentCitizenId);

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReportStatus>(status, true, out var parsedStatus))
        {
            if (parsedStatus == ReportStatus.EnReparacion)
            {
                query = query.Where(r => r.Status == ReportStatus.EnReparacion || (r.Status == ReportStatus.EnRevision && r.AssignedCrew != null && r.AssignedCrew != ""));
            }
            else if (parsedStatus == ReportStatus.EnRevision)
            {
                query = query.Where(r => r.Status == ReportStatus.EnRevision && (r.AssignedCrew == null || r.AssignedCrew == ""));
            }
            else
            {
                query = query.Where(r => r.Status == parsedStatus);
            }
        }

        var total = await query.CountAsync();

        var rawItems = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.Description,
                r.Latitude,
                r.Longitude,
                r.Address,
                r.PhotoUrl,
                r.Status,
                r.Urgency,
                r.Jurisdiction,
                r.CreatedAt,
                r.UpdatedAt,
                r.AssignedCrew,
                r.DamageType
            })
            .ToListAsync();

        var items = rawItems.Select(r => MapListItemDto(
            r.Id, r.Description, r.Latitude, r.Longitude, r.Address, r.PhotoUrl,
            r.Status, r.Urgency, r.Jurisdiction, r.CreatedAt, r.UpdatedAt, r.AssignedCrew, r.DamageType)).ToList();

        return Ok(new PagedResult<CitizenReportListItemDto>(items, total, page, pageSize));
    }

    [HttpGet("map")]
    public async Task<ActionResult<List<CitizenReportListItemDto>>> GetMapReports()
    {
        var rawItems = await _db.Reports
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .Take(200)
            .Select(r => new
            {
                r.Id,
                r.Description,
                r.Latitude,
                r.Longitude,
                r.Address,
                r.PhotoUrl,
                r.Status,
                r.Urgency,
                r.Jurisdiction,
                r.CreatedAt,
                r.UpdatedAt,
                r.AssignedCrew,
                r.DamageType
            })
            .ToListAsync();

        var items = rawItems.Select(r => MapListItemDto(
            r.Id, r.Description, r.Latitude, r.Longitude, r.Address, r.PhotoUrl,
            r.Status, r.Urgency, r.Jurisdiction, r.CreatedAt, r.UpdatedAt, r.AssignedCrew, r.DamageType)).ToList();

        return Ok(items);
    }

    private static CitizenReportListItemDto MapListItemDto(
        Guid id,
        string description,
        double latitude,
        double longitude,
        string? address,
        string? photoUrl,
        ReportStatus status,
        UrgencyLevel urgency,
        Jurisdiction jurisdiction,
        DateTime createdAt,
        DateTime updatedAt,
        string? assignedCrew,
        string? damageTypeValue)
    {
        var effectiveStatus = (status == ReportStatus.EnRevision && !string.IsNullOrWhiteSpace(assignedCrew))
            ? ReportStatus.EnReparacion
            : status;

        var folio = $"#REP-SMA-{id.ToString("N")[..4].ToUpperInvariant()}";
        var step = effectiveStatus switch
        {
            ReportStatus.Nuevo => 1,
            ReportStatus.EnRevision => 2,
            ReportStatus.EnReparacion => 3,
            ReportStatus.Reparado => 4,
            _ => 1
        };
        var crew = !string.IsNullOrWhiteSpace(assignedCrew)
            ? assignedCrew
            : effectiveStatus switch
            {
                ReportStatus.EnReparacion => "Cuadrilla ZN-04 (Pavimento)",
                ReportStatus.Reparado => "Cuadrilla ZC-01 (Bacheo)",
                _ => null
            };
        var estTime = effectiveStatus == ReportStatus.EnReparacion ? "Hoy, 16:30 hrs" : null;
        var rating = effectiveStatus == ReportStatus.Reparado ? 4.9 : (double?)null;
        var damageType = !string.IsNullOrWhiteSpace(damageTypeValue) ? damageTypeValue : "Bache Profundo";

        return new CitizenReportListItemDto(
            id,
            description,
            latitude,
            longitude,
            address,
            photoUrl,
            effectiveStatus.ToString(),
            urgency.ToString(),
            jurisdiction.ToString(),
            createdAt,
            updatedAt,
            folio,
            damageType,
            crew,
            step,
            estTime,
            rating);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CitizenReportDetailDto>> GetReport(Guid id)
    {
        var report = await _db.Reports
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new Report
            {
                Id = r.Id,
                Description = r.Description,
                DamageType = r.DamageType,
                References = r.References,
                AssignedCrew = r.AssignedCrew,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                Address = r.Address,
                PhotoUrl = r.PhotoUrl,
                Status = r.Status,
                Urgency = r.Urgency,
                Jurisdiction = r.Jurisdiction,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                Notes = r.Notes.Select(n => new ReportNote
                {
                    Id = n.Id,
                    Text = n.Text,
                    StatusAtTime = n.StatusAtTime,
                    CreatedAt = n.CreatedAt
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (report is null)
        {
            return NotFound(new { message = "Reporte no encontrado." });
        }

        return Ok(MapDetail(report));
    }

    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<CitizenReportDetailDto>> CreateReport(
        [FromForm] CreateCitizenReportRequest request,
        CancellationToken cancellationToken)
    {
        var description = request.Description;
        if (string.IsNullOrWhiteSpace(description) && !string.IsNullOrWhiteSpace(request.DamageType))
        {
            description = request.DamageType;
            if (!string.IsNullOrWhiteSpace(request.References))
            {
                description += $": {request.References}";
            }
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            description = "Bache reportado por ciudadano";
        }

        if (description.Trim().Length > 1000)
        {
            description = description.Trim().Substring(0, 1000);
        }

        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Las coordenadas de la ubicación no son válidas." });
        }

        var jurisdiction = Jurisdiction.Municipal;
        if (!string.IsNullOrWhiteSpace(request.Jurisdiction) &&
            !Enum.TryParse(request.Jurisdiction, true, out jurisdiction))
        {
            jurisdiction = Jurisdiction.Municipal;
        }
        if (!string.IsNullOrWhiteSpace(request.Address))
        {
            var matchedSegment = DbSeeder.StreetSegments.FirstOrDefault(s =>
                request.Address.Contains(s.Name, StringComparison.OrdinalIgnoreCase));
            if (matchedSegment is not null)
            {
                jurisdiction = matchedSegment.Jurisdiction;
            }
        }

        string? photoUrl = null;
        byte[]? photoData = null;
        string? photoContentType = null;
        if (request.Photo is not null)
        {
            try
            {
                var relativePath = await _storage.SaveReportPhotoAsync(request.Photo, cancellationToken);
                photoUrl = relativePath;

                await using var ms = new MemoryStream();
                await request.Photo.CopyToAsync(ms, cancellationToken);
                photoData = ms.ToArray();
                photoContentType = string.IsNullOrWhiteSpace(request.Photo.ContentType)
                    ? "image/jpeg"
                    : request.Photo.ContentType;
            }
            catch (InvalidOperationException error)
            {
                return BadRequest(new { message = error.Message });
            }
        }

        var factory = new GeometryFactory(new PrecisionModel(), Srid);
        var latitude = Math.Round(request.Latitude, 6);
        var longitude = Math.Round(request.Longitude, 6);
        var normalizedAddress = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        // Regla de negocio: Un reporte solo es Urgente (Alta) cuando existen 3 o más reportes en esa misma ubicación
        // (~55 metros de radio o misma dirección vial).
        const double proximityThresholdDegrees = 0.0005;
        var minLat = latitude - proximityThresholdDegrees;
        var maxLat = latitude + proximityThresholdDegrees;
        var minLng = longitude - proximityThresholdDegrees;
        var maxLng = longitude + proximityThresholdDegrees;
        var addressKey = normalizedAddress?.Split(',')[0].Trim().ToLowerInvariant();

        var existingInSameLocation = await _db.Reports
            .Where(r =>
                r.Status != ReportStatus.Reparado &&
                ((r.Latitude >= minLat && r.Latitude <= maxLat && r.Longitude >= minLng && r.Longitude <= maxLng) ||
                 (!string.IsNullOrEmpty(addressKey) && r.Address != null && r.Address.ToLower().StartsWith(addressKey))))
            .ToListAsync(cancellationToken);

        var totalReportsAtLocation = existingInSameLocation.Count + 1;
        var computedUrgency = totalReportsAtLocation >= 3
            ? UrgencyLevel.Alta
            : totalReportsAtLocation == 2
                ? UrgencyLevel.Media
                : UrgencyLevel.Baja;

        if (existingInSameLocation.Count > 0)
        {
            var adminId = await _db.Users
                .OrderBy(u => u.CreatedAt)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(cancellationToken);

            foreach (var existingReport in existingInSameLocation)
            {
                if (existingReport.Urgency < computedUrgency)
                {
                    existingReport.Urgency = computedUrgency;
                    existingReport.UpdatedAt = DateTime.UtcNow;

                    if (computedUrgency == UrgencyLevel.Alta && adminId != Guid.Empty)
                    {
                        _db.ReportNotes.Add(new ReportNote
                        {
                            ReportId = existingReport.Id,
                            AdminId = adminId,
                            StatusAtTime = existingReport.Status,
                            Text = $"Urgencia elevada automáticamente a ALTA al acumular {totalReportsAtLocation} reportes ciudadanos en esta misma ubicación.",
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }
            }
        }

        var report = new Report
        {
            Description = description.Trim(),
            DamageType = string.IsNullOrWhiteSpace(request.DamageType) ? "Bache Profundo" : request.DamageType.Trim(),
            References = string.IsNullOrWhiteSpace(request.References) ? null : request.References.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            Location = factory.CreatePoint(new Coordinate(longitude, latitude)),
            Address = normalizedAddress,
            PhotoUrl = photoUrl,
            PhotoData = photoData,
            PhotoContentType = photoContentType,
            Status = ReportStatus.Nuevo,
            Urgency = computedUrgency,
            Jurisdiction = jurisdiction,
            ReportedByCitizenId = CurrentCitizenId
        };

        _db.Reports.Add(report);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetReport), new { id = report.Id }, MapDetail(report));
    }

    private static CitizenReportDetailDto MapDetail(Report report)
    {
        var effectiveStatus = (report.Status == ReportStatus.EnRevision && !string.IsNullOrWhiteSpace(report.AssignedCrew))
            ? ReportStatus.EnReparacion
            : report.Status;

        var history = report.Notes
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new CitizenReportHistoryDto(
                n.StatusAtTime?.ToString() ?? effectiveStatus.ToString(),
                n.Text,
                n.CreatedAt))
            .ToList();

        var folio = $"#REP-SMA-{report.Id.ToString("N")[..4].ToUpperInvariant()}";
        var step = effectiveStatus switch
        {
            ReportStatus.Nuevo => 1,
            ReportStatus.EnRevision => 2,
            ReportStatus.EnReparacion => 3,
            ReportStatus.Reparado => 4,
            _ => 1
        };
        var crew = !string.IsNullOrWhiteSpace(report.AssignedCrew)
            ? report.AssignedCrew
            : effectiveStatus switch
            {
                ReportStatus.EnReparacion => "Cuadrilla ZN-04 (Pavimento)",
                ReportStatus.Reparado => "Cuadrilla ZC-01 (Bacheo)",
                _ => null
            };
        var estTime = effectiveStatus == ReportStatus.EnReparacion ? "Hoy, 16:30 hrs" : null;
        var rating = effectiveStatus == ReportStatus.Reparado ? 4.9 : (double?)null;

        return new CitizenReportDetailDto(
            report.Id,
            report.Description,
            report.Latitude,
            report.Longitude,
            report.Address,
            report.PhotoUrl,
            effectiveStatus.ToString(),
            report.Urgency.ToString(),
            report.Jurisdiction.ToString(),
            report.CreatedAt,
            report.UpdatedAt,
            history,
            folio,
            report.DamageType ?? "Bache Profundo",
            crew,
            step,
            estTime,
            rating,
            report.References);
    }
}
