using System.Security.Claims;
using System.Text.Json;
using Baches.Api.Data;
using Baches.Api.Domain;
using Baches.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Baches.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Municipal,Estatal,Federal")]
public class ReportsController : ControllerBase
{
    private const int Srid = 4326;
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;

    public ReportsController(AppDbContext db, IHttpClientFactory httpClientFactory)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
    }

    private Jurisdiction CurrentJurisdiction
    {
        get
        {
            var roleClaim = User.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<Jurisdiction>(roleClaim, true, out var j) ? j : Jurisdiction.Municipal;
        }
    }

    private Guid CurrentAdminId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<PagedResult<ReportListItemDto>>> GetReports(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? status,
        [FromQuery] string? urgency,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var query = _db.Reports.AsNoTracking();

        var jurParam = Request.Query["jurisdiction"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(jurParam) && Enum.TryParse<Jurisdiction>(jurParam, true, out var requestedJur))
        {
            query = query.Where(r => r.Jurisdiction == requestedJur);
        }
        else if (Request.Query.ContainsKey("jurisdiction") && (jurParam == "Todas" || string.IsNullOrWhiteSpace(jurParam)))
        {
            // Sin filtro de jurisdicción
        }
        else
        {
            query = query.Where(r => r.Jurisdiction == CurrentJurisdiction);
        }

        if (from.HasValue)
        {
            query = query.Where(r => r.CreatedAt >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(r => r.CreatedAt <= to.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReportStatus>(status, true, out var parsedStatus))
        {
            if (parsedStatus == ReportStatus.EnRevision)
            {
                query = query.Where(r => r.Status == ReportStatus.EnRevision || r.Status == ReportStatus.EnReparacion);
            }
            else
            {
                query = query.Where(r => r.Status == parsedStatus);
            }
        }

        if (!string.IsNullOrWhiteSpace(urgency) && Enum.TryParse<UrgencyLevel>(urgency, true, out var parsedUrgency))
        {
            query = query.Where(r => r.Urgency == parsedUrgency);
        }

        var total = await query.CountAsync();

        var items = await query
            .Include(r => r.ReportedByCitizen)
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ReportListItemDto(
                r.Id,
                r.Description,
                r.Latitude,
                r.Longitude,
                r.Address,
                r.PhotoUrl,
                r.Status == ReportStatus.EnReparacion ? ReportStatus.EnRevision.ToString() : r.Status.ToString(),
                r.Urgency.ToString(),
                r.Jurisdiction.ToString(),
                r.CreatedAt,
                r.UpdatedAt,
                r.AssignedCrew,
                r.ReportedByCitizen != null ? r.ReportedByCitizen.FullName : "Sofía Morales",
                r.ReportedByCitizen != null ? r.ReportedByCitizen.Email : "ciudadano@sma.gob.mx",
                r.ReportedByCitizen != null ? r.ReportedByCitizen.Phone : "415 123 4567",
                r.DamageType,
                r.References))
            .ToListAsync();

        return Ok(new PagedResult<ReportListItemDto>(items, total, page, pageSize));
    }

    [HttpGet("heatmap")]
    public async Task<ActionResult<IReadOnlyList<HeatPointDto>>> GetHeatmap([FromQuery] string? jurisdiction)
    {
        var query = _db.Reports.AsNoTracking();
        var jurParam = jurisdiction ?? Request.Query["jurisdiction"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(jurParam) && Enum.TryParse<Jurisdiction>(jurParam, true, out var requestedJur))
        {
            query = query.Where(r => r.Jurisdiction == requestedJur);
        }
        else if (!Request.Query.ContainsKey("jurisdiction"))
        {
            query = query.Where(r => r.Jurisdiction == CurrentJurisdiction);
        }

        var points = await query
            .Select(r => new HeatPointDto(
                r.Id,
                r.Latitude,
                r.Longitude,
                r.Urgency.ToString(),
                r.Status.ToString()))
            .ToListAsync();

        return Ok(points);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<SummaryDto>> GetSummary([FromQuery] string? jurisdiction)
    {
        var query = _db.Reports.AsNoTracking();
        var jurParam = jurisdiction ?? Request.Query["jurisdiction"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(jurParam) && Enum.TryParse<Jurisdiction>(jurParam, true, out var requestedJur))
        {
            query = query.Where(r => r.Jurisdiction == requestedJur);
        }
        else if (!Request.Query.ContainsKey("jurisdiction"))
        {
            query = query.Where(r => r.Jurisdiction == CurrentJurisdiction);
        }

        var total = await query.CountAsync();
        var nuevos = await query.CountAsync(r => r.Status == ReportStatus.Nuevo);
        var enRevision = await query.CountAsync(r => r.Status == ReportStatus.EnRevision || r.Status == ReportStatus.EnReparacion);
        var reparados = await query.CountAsync(r => r.Status == ReportStatus.Reparado);
        var urgenciaAlta = await query.CountAsync(r => r.Urgency == UrgencyLevel.Alta);

        return Ok(new SummaryDto(total, nuevos, enRevision, reparados, urgenciaAlta));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReportDetailDto>> GetReport(Guid id)
    {
        var report = await _db.Reports
            .AsNoTracking()
            .Include(r => r.ReportedByCitizen)
            .Include(r => r.UpdatedByAdmin)
            .Include(r => r.Notes)
                .ThenInclude(n => n.Admin)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (report is null)
        {
            return NotFound(new { message = "Reporte no encontrado." });
        }

        return Ok(MapDetail(report));
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ReportDetailDto>> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest request)
    {
        if (!Enum.TryParse<ReportStatus>(request.Status, true, out var newStatus))
        {
            return BadRequest(new { message = "Estatus inválido. Valores permitidos: Nuevo, EnRevision, EnReparacion, Reparado." });
        }

        var report = await _db.Reports
            .Include(r => r.ReportedByCitizen)
            .Include(r => r.Notes)
                .ThenInclude(n => n.Admin)
            .Include(r => r.UpdatedByAdmin)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (report is null)
        {
            return NotFound(new { message = "Reporte no encontrado." });
        }

        if (report.Status == ReportStatus.Reparado)
        {
            return BadRequest(new { message = "El reporte ya está reparado y su estatus no puede modificarse." });
        }

        var previousStatus = report.Status;
        if (!string.IsNullOrWhiteSpace(request.AssignedCrew))
        {
            report.AssignedCrew = request.AssignedCrew.Trim();
            if (newStatus == ReportStatus.EnRevision)
            {
                newStatus = ReportStatus.EnReparacion;
            }
        }
        else if (newStatus == ReportStatus.EnRevision && !string.IsNullOrWhiteSpace(report.AssignedCrew))
        {
            newStatus = ReportStatus.EnReparacion;
        }

        var statusChanged = previousStatus != newStatus;
        var technicalNote = request.TechnicalNote?.Trim();

        report.Status = newStatus;
        report.UpdatedAt = DateTime.UtcNow;
        report.UpdatedByAdminId = CurrentAdminId;

        if (statusChanged || !string.IsNullOrWhiteSpace(technicalNote))
        {
            var historyText = !string.IsNullOrWhiteSpace(technicalNote)
                ? technicalNote
                : $"Estatus cambiado de {StatusLabel(previousStatus)} a {StatusLabel(newStatus)}.";

            _db.ReportNotes.Add(new ReportNote
            {
                ReportId = report.Id,
                AdminId = CurrentAdminId,
                Text = historyText,
                StatusAtTime = newStatus,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();

        var updated = await _db.Reports
            .AsNoTracking()
            .Include(r => r.ReportedByCitizen)
            .Include(r => r.UpdatedByAdmin)
            .Include(r => r.Notes)
                .ThenInclude(n => n.Admin)
            .FirstAsync(r => r.Id == id);

        return Ok(MapDetail(updated));
    }

    [HttpPut("{id:guid}/location")]
    public async Task<ActionResult<ReportDetailDto>> UpdateLocation(Guid id, [FromBody] UpdateLocationRequest request)
    {
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            return BadRequest(new { message = "Coordenadas fuera de rango válido." });
        }

        var report = await _db.Reports
            .Include(r => r.ReportedByCitizen)
            .Include(r => r.Notes)
                .ThenInclude(n => n.Admin)
            .Include(r => r.UpdatedByAdmin)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (report is null)
        {
            return NotFound(new { message = "Reporte no encontrado." });
        }

        var factory = new GeometryFactory(new PrecisionModel(), Srid);
        report.Latitude = Math.Round(request.Latitude, 6);
        report.Longitude = Math.Round(request.Longitude, 6);
        report.Location = factory.CreatePoint(new Coordinate(report.Longitude, report.Latitude));

        if (!string.IsNullOrWhiteSpace(request.Address))
        {
            report.Address = request.Address.Trim();
        }

        report.UpdatedAt = DateTime.UtcNow;
        report.UpdatedByAdminId = CurrentAdminId;

        await _db.SaveChangesAsync();

        var updated = await _db.Reports
            .AsNoTracking()
            .Include(r => r.ReportedByCitizen)
            .Include(r => r.UpdatedByAdmin)
            .Include(r => r.Notes)
                .ThenInclude(n => n.Admin)
            .FirstAsync(r => r.Id == id);

        return Ok(MapDetail(updated));
    }

    [HttpGet("geocode/reverse")]
    [AllowAnonymous]
    public async Task<ActionResult<GeocodeResultDto>> ReverseGeocode([FromQuery] double lat, [FromQuery] double lng)
    {
        if (lat is < -90 or > 90 || lng is < -180 or > 180)
        {
            return BadRequest(new { message = "Coordenadas inválidas." });
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.Add("User-Agent", "BachesApp/1.0 (contacto@baches.gob.mx)");

            var url = $"https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}&lon={lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            var response = await client.GetAsync(url);

            if (response.IsSuccessStatusCode)
            {
                using var stream = await response.Content.ReadAsStreamAsync();
                using var doc = await JsonDocument.ParseAsync(stream);
                var root = doc.RootElement;

                string? road = null;
                string? houseNumber = null;
                string? neighbourhood = null;
                string? city = null;
                string? state = null;

                if (root.TryGetProperty("address", out var addr))
                {
                    if (addr.TryGetProperty("road", out var r) || addr.TryGetProperty("pedestrian", out r) || addr.TryGetProperty("residential", out r)) road = r.GetString();
                    if (addr.TryGetProperty("house_number", out var hn)) houseNumber = hn.GetString();
                    if (addr.TryGetProperty("neighbourhood", out var n) || addr.TryGetProperty("suburb", out n) || addr.TryGetProperty("quarter", out n)) neighbourhood = n.GetString();
                    if (addr.TryGetProperty("city", out var c) || addr.TryGetProperty("town", out c) || addr.TryGetProperty("village", out c) || addr.TryGetProperty("municipality", out c)) city = c.GetString();
                    if (addr.TryGetProperty("state", out var st)) state = st.GetString();
                }

                var displayName = root.TryGetProperty("display_name", out var dn) ? dn.GetString() : null;

                var streetPart = !string.IsNullOrEmpty(road)
                    ? (string.IsNullOrEmpty(houseNumber) ? road : $"{road} #{houseNumber}")
                    : null;
                var parts = new[] { streetPart, neighbourhood, city, state }
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Distinct()
                    .ToList();

                var formatted = parts.Count > 0
                    ? string.Join(", ", parts)
                    : displayName ?? $"{lat:F6}, {lng:F6}";

                return Ok(new GeocodeResultDto(formatted, road, houseNumber, neighbourhood, city ?? state, lat, lng));
            }
        }
        catch
        {
            // Ignorado, fallback a continuación
        }

        return Ok(new GeocodeResultDto(
            $"Ubicación ({lat:F5}, {lng:F5})",
            null,
            null,
            null,
            null,
            lat,
            lng));
    }

    [HttpGet("geocode/search")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<GeocodeSearchResultDto>>> SearchAddress([FromQuery] string q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(Array.Empty<GeocodeSearchResultDto>());
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.Add("User-Agent", "BachesApp/1.0 (contacto@baches.gob.mx)");

            var query = q.Trim();
            if (!query.ToLowerInvariant().Contains("san miguel"))
            {
                query += ", San Miguel de Allende, Guanajuato";
            }

            var url = $"https://nominatim.openstreetmap.org/search?format=jsonv2&q={Uri.EscapeDataString(query)}&countrycodes=mx&limit=5";
            var response = await client.GetAsync(url);

            if (response.IsSuccessStatusCode)
            {
                using var stream = await response.Content.ReadAsStreamAsync();
                using var doc = await JsonDocument.ParseAsync(stream);
                var list = new List<GeocodeSearchResultDto>();

                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    if (item.TryGetProperty("lat", out var latProp) &&
                        item.TryGetProperty("lon", out var lonProp) &&
                        double.TryParse(latProp.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var latVal) &&
                        double.TryParse(lonProp.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var lonVal))
                    {
                        var displayName = item.TryGetProperty("display_name", out var dn) ? dn.GetString() ?? query : query;
                        list.Add(new GeocodeSearchResultDto(displayName, latVal, lonVal));
                    }
                }

                if (list.Count > 0)
                {
                    return Ok(list);
                }
            }
        }
        catch
        {
            // Ignorado
        }

        return Ok(Array.Empty<GeocodeSearchResultDto>());
    }

    private static string StatusLabel(ReportStatus status) => status switch
    {
        ReportStatus.Nuevo => "Nuevo",
        ReportStatus.EnRevision => "En revisión",
        ReportStatus.EnReparacion => "En reparación",
        ReportStatus.Reparado => "Reparado",
        _ => status.ToString()
    };

    private static ReportDetailDto MapDetail(Report report)
    {
        var notes = report.Notes
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new ReportNoteDto(
                n.Id,
                n.Text,
                n.StatusAtTime == ReportStatus.EnReparacion ? ReportStatus.EnRevision.ToString() : n.StatusAtTime?.ToString(),
                n.Admin?.FullName ?? "Sistema",
                n.CreatedAt))
            .ToList();

        var adminStatus = report.Status == ReportStatus.EnReparacion
            ? ReportStatus.EnRevision.ToString()
            : report.Status.ToString();

        return new ReportDetailDto(
            report.Id,
            report.Description,
            report.Latitude,
            report.Longitude,
            report.Address,
            report.PhotoUrl,
            adminStatus,
            report.Urgency.ToString(),
            report.Jurisdiction.ToString(),
            report.CreatedAt,
            report.UpdatedAt,
            report.UpdatedByAdmin?.FullName,
            notes,
            report.AssignedCrew,
            report.ReportedByCitizen?.FullName ?? "Sofía Morales",
            report.ReportedByCitizen?.Email ?? "ciudadano@sma.gob.mx",
            report.ReportedByCitizen?.Phone ?? "415 123 4567",
            report.DamageType,
            report.References);
    }
}
