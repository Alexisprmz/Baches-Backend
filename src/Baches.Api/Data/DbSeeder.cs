using Baches.Api.Domain;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Baches.Api.Data;

public record StreetSegment(
    string Name,
    Jurisdiction Jurisdiction,
    double StartLat,
    double StartLng,
    double EndLat,
    double EndLng,
    int MinNumber,
    int MaxNumber,
    string Neighborhood,
    bool IsKilometer = false);

public static class DbSeeder
{
    public const string DefaultPassword = "Admin123!";
    private const int Srid = 4326;

    public static readonly List<StreetSegment> StreetSegments = new()
    {
        // --- JURISDICCIÓN MUNICIPAL (Centro histórico y calles locales urbanas) ---
        new StreetSegment("Calle Correo", Jurisdiction.Municipal, 20.91425, -100.74315, 20.91365, -100.73780, 1, 120, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calle Hidalgo", Jurisdiction.Municipal, 20.91505, -100.74360, 20.91920, -100.74395, 1, 95, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calle Umarán", Jurisdiction.Municipal, 20.91415, -100.74450, 20.91340, -100.74890, 1, 80, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calle Zacateros", Jurisdiction.Municipal, 20.91325, -100.74705, 20.90855, -100.74850, 1, 115, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calle San Francisco", Jurisdiction.Municipal, 20.91480, -100.74335, 20.91520, -100.73945, 1, 88, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calle Pila Seca", Jurisdiction.Municipal, 20.91185, -100.74690, 20.91090, -100.75050, 1, 48, "Zona Centro, San Miguel de Allende, Gto."),
        new StreetSegment("Calzada de la Luz", Jurisdiction.Municipal, 20.92050, -100.74460, 20.92285, -100.74080, 10, 140, "Barrio de Guadalupe, San Miguel de Allende, Gto."),
        new StreetSegment("Ancha de San Antonio", Jurisdiction.Municipal, 20.90800, -100.74880, 20.90250, -100.75180, 1, 90, "Col. San Antonio, San Miguel de Allende, Gto."),
        new StreetSegment("Avenida Independencia", Jurisdiction.Municipal, 20.92550, -100.74100, 20.92980, -100.73750, 20, 210, "Col. Independencia, San Miguel de Allende, Gto."),
        new StreetSegment("Calle Mesones", Jurisdiction.Municipal, 20.91630, -100.74600, 20.91680, -100.73900, 1, 105, "Zona Centro, San Miguel de Allende, Gto."),

        // --- JURISDICCIÓN ESTATAL (Bulevares y vialidades de enlace estatal) ---
        new StreetSegment("Boulevard de la Conspiración", Jurisdiction.Estatal, 20.91150, -100.72450, 20.90200, -100.71500, 15, 280, "San Miguel de Allende, Gto."),
        new StreetSegment("Calzada de la Aurora", Jurisdiction.Estatal, 20.92200, -100.73900, 20.92950, -100.73400, 1, 130, "La Aurora, San Miguel de Allende, Gto."),
        new StreetSegment("Camino a la Presa", Jurisdiction.Estatal, 20.90400, -100.75400, 20.89750, -100.76100, 1, 180, "La Presa, San Miguel de Allende, Gto."),
        new StreetSegment("Carretera Estatal San Miguel - Dolores Hidalgo (GTO 53)", Jurisdiction.Estatal, 20.93200, -100.74600, 20.96500, -100.76500, 1, 12, "Guanajuato", IsKilometer: true),

        // --- JURISDICCIÓN FEDERAL (Carreteras federales y libramientos SCT) ---
        new StreetSegment("Carretera Federal 51 (San Miguel - Celaya)", Jurisdiction.Federal, 20.88500, -100.76300, 20.84500, -100.77600, 1, 15, "Guanajuato", IsKilometer: true),
        new StreetSegment("Carretera Federal 111 (San Miguel - Querétaro)", Jurisdiction.Federal, 20.90400, -100.71000, 20.89200, -100.67000, 1, 20, "Guanajuato", IsKilometer: true),
        new StreetSegment("Libramiento José Manuel Zavala (Vía Federal 51D)", Jurisdiction.Federal, 20.88600, -100.75500, 20.90800, -100.72500, 1, 10, "San Miguel de Allende, Gto.", IsKilometer: true),
    };

    public static async Task SeedAsync(AppDbContext db)
    {
        // Administrador único para las 3 jurisdicciones
        var adminUser = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@sma.gob.mx")
            ?? await db.Users.FirstOrDefaultAsync();

        if (adminUser is null)
        {
            adminUser = new User
            {
                Email = "admin@sma.gob.mx",
                FullName = "Administrador General",
                Role = Jurisdiction.Municipal,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(DefaultPassword)
            };
            db.Users.Add(adminUser);
            await db.SaveChangesAsync();
        }
        else
        {
            adminUser.Email = "admin@sma.gob.mx";
            adminUser.FullName = "Administrador General";
            adminUser.Role = Jurisdiction.Municipal;
            adminUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword(DefaultPassword);
        }

        // Remover cualquier otro perfil de administrador para que solo exista un perfil
        var extraUsers = await db.Users.Where(u => u.Id != adminUser.Id).ToListAsync();
        if (extraUsers.Count > 0)
        {
            foreach (var extra in extraUsers)
            {
                var oldNotes = await db.ReportNotes.Where(n => n.AdminId == extra.Id).ToListAsync();
                foreach (var note in oldNotes) note.AdminId = adminUser.Id;

                var oldReports = await db.Reports.Where(r => r.UpdatedByAdminId == extra.Id).ToListAsync();
                foreach (var rep in oldReports) rep.UpdatedByAdminId = adminUser.Id;
            }
            db.Users.RemoveRange(extraUsers);
            await db.SaveChangesAsync();
        }

        var citizen = await db.Citizens.FirstOrDefaultAsync(c => c.Email == "ciudadano@sma.gob.mx");
        if (citizen is null)
        {
            citizen = new Citizen
            {
                Email = "ciudadano@sma.gob.mx",
                FullName = "Sofía Morales",
                Phone = "415 123 4567",
                Colonia = "Palmita de Landeta",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Ciudadano123!"),
                IsVerified = true,
                VerificationCode = "481516"
            };
            db.Citizens.Add(citizen);
            await db.SaveChangesAsync();
        }

        if (await db.Reports.AnyAsync())
        {
            var citizenReportsCount = await db.Reports.CountAsync(r => r.ReportedByCitizenId == citizen.Id);
            if (citizenReportsCount < 4)
            {
                var reportsToAssign = await db.Reports.Take(5).ToListAsync();
                var dTypes = new[] { "Bache Profundo", "Socavón en calzada", "Hundimiento severo", "Desprendimiento de adoquín", "Bache Profundo" };
                var addrs = new[] { "Calle Cardón #64, Palmita de Landeta", "Calle Hidalgo #65, Zona Centro", "Av. Independencia #52, San Rafael", "Calle del Recreo #18, Centro Histórico", "Calle Correo #12, Zona Centro" };
                var stList = new[] { ReportStatus.EnReparacion, ReportStatus.Reparado, ReportStatus.Nuevo, ReportStatus.Reparado, ReportStatus.EnRevision };
                for (int i = 0; i < reportsToAssign.Count; i++)
                {
                    reportsToAssign[i].ReportedByCitizenId = citizen.Id;
                    reportsToAssign[i].DamageType = dTypes[i % dTypes.Length];
                    reportsToAssign[i].Address = addrs[i % addrs.Length];
                    reportsToAssign[i].Status = stList[i % stList.Length];
                }
                await db.SaveChangesAsync();
            }

            // Sincronizar reportes existentes para garantizar que su ubicación coincida 100% con su dirección
            await AlignExistingReportsAsync(db);
            return;
        }

        var random = new Random(20250101);
        var factory = new GeometryFactory(new PrecisionModel(), Srid);

        var descriptions = new[]
        {
            "Bache profundo en carril derecho, riesgo para motociclistas.",
            "Pavimento agrietado con desprendimiento de material.",
            "Hundimiento severo que acumula agua de lluvia.",
            "Bache superficial de gran extensión sobre el arroyo vehicular.",
            "Socavón en el cruce peatonal, requiere señalización inmediata.",
            "Deterioro del pavimento posterior a una obra reciente.",
            "Grieta longitudinal con pérdida de base en banquina.",
            "Bache sobre la línea de alto, afecta el flujo del crucero."
        };

        var notes = new[]
        {
            "Reporte validado en campo por la cuadrilla.",
            "Se programa bacheo para la próxima semana.",
            "Trabajo concluido, se aplicó concreto asfáltico en caliente.",
            "Se colocó señalización preventiva temporal.",
        };

        var statuses = new[] { ReportStatus.Nuevo, ReportStatus.Nuevo, ReportStatus.EnRevision, ReportStatus.Reparado };
        var urgencies = new[] { UrgencyLevel.Baja, UrgencyLevel.Media, UrgencyLevel.Alta };

        var reports = new List<Report>();

        for (var i = 0; i < 45; i++)
        {
            var roll = random.Next(100);
            var jurisdiction = roll switch
            {
                < 60 => Jurisdiction.Municipal,
                < 85 => Jurisdiction.Estatal,
                _ => Jurisdiction.Federal
            };

            var segmentsForJurisdiction = StreetSegments.Where(s => s.Jurisdiction == jurisdiction).ToList();
            var segment = segmentsForJurisdiction[random.Next(segmentsForJurisdiction.Count)];

            // Interpolación precisa a lo largo de la calle real
            var t = 0.05 + random.NextDouble() * 0.90;
            var lat = segment.StartLat + t * (segment.EndLat - segment.StartLat);
            var lng = segment.StartLng + t * (segment.EndLng - segment.StartLng);

            // Pequeño desplazamiento lateral realista (1 a 3 metros para carril vial)
            lat += (random.NextDouble() - 0.5) * 0.00004;
            lng += (random.NextDouble() - 0.5) * 0.00004;

            var number = (int)Math.Round(segment.MinNumber + t * (segment.MaxNumber - segment.MinNumber));
            var address = segment.IsKilometer
                ? $"{segment.Name} Km {number}, {segment.Neighborhood}"
                : $"{segment.Name} #{number}, {segment.Neighborhood}";

            var createdAt = DateTime.UtcNow.AddDays(-random.Next(0, 90)).AddHours(-random.Next(0, 24));
            var status = statuses[random.Next(statuses.Length)];

            var report = new Report
            {
                Description = descriptions[random.Next(descriptions.Length)],
                Latitude = Math.Round(lat, 6),
                Longitude = Math.Round(lng, 6),
                Location = factory.CreatePoint(new Coordinate(Math.Round(lng, 6), Math.Round(lat, 6))),
                Address = address,
                PhotoUrl = null,
                Status = status,
                Urgency = urgencies[random.Next(urgencies.Length)],
                Jurisdiction = jurisdiction,
                CreatedAt = createdAt,
                UpdatedAt = createdAt
            };

            if (status != ReportStatus.Nuevo)
            {
                report.UpdatedAt = createdAt.AddDays(random.Next(1, 5));
            }

            reports.Add(report);
        }

        db.Reports.AddRange(reports);
        await db.SaveChangesAsync();

        var processed = reports.Where(r => r.Status != ReportStatus.Nuevo).Take(8).ToList();
        var admin = await db.Users.FirstAsync(u => u.Role == Jurisdiction.Municipal);
        foreach (var report in processed)
        {
            db.ReportNotes.Add(new ReportNote
            {
                ReportId = report.Id,
                AdminId = admin.Id,
                Text = notes[random.Next(notes.Length)],
                StatusAtTime = report.Status,
                CreatedAt = report.UpdatedAt
            });
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Alinea las coordenadas y direcciones de los reportes iniciales de demostración para que
    /// concuerden con la ubicación real de su calle. Los reportes que ya fueron corregidos
    /// manualmente por un administrador (ubicación exacta desde el mapa) se respetan y no se tocan.
    /// </summary>
    public static async Task AlignExistingReportsAsync(AppDbContext db)
    {
        var factory = new GeometryFactory(new PrecisionModel(), Srid);
        var reports = await db.Reports
            .Where(r => r.UpdatedByAdminId == null && r.ReportedByCitizenId == null)
            .ToListAsync();

        foreach (var report in reports)
        {
            // Encontrar el segmento de calle que coincida con la dirección.
            // Si la dirección no corresponde a ninguna calle conocida, se respeta
            // la ubicación actual para no desplazar el reporte a un punto arbitrario.
            var matchingSegment = StreetSegments.FirstOrDefault(s =>
                s.Jurisdiction == report.Jurisdiction &&
                report.Address != null &&
                report.Address.Contains(s.Name, StringComparison.OrdinalIgnoreCase));

            if (matchingSegment == null)
            {
                continue;
            }

            // Extraer el número exterior existente si lo hay
            int number = matchingSegment.MinNumber;
            if (report.Address != null)
            {
                var hashIndex = report.Address.IndexOf('#');
                if (hashIndex >= 0)
                {
                    var numStr = new string(report.Address.Substring(hashIndex + 1).TakeWhile(char.IsDigit).ToArray());
                    if (int.TryParse(numStr, out var parsedNum) && parsedNum > 0)
                    {
                        number = Math.Clamp(parsedNum, matchingSegment.MinNumber, matchingSegment.MaxNumber);
                    }
                }
            }

            var range = Math.Max(1, matchingSegment.MaxNumber - matchingSegment.MinNumber);
            var t = Math.Clamp((double)(number - matchingSegment.MinNumber) / range, 0.05, 0.95);

            var lat = matchingSegment.StartLat + t * (matchingSegment.EndLat - matchingSegment.StartLat);
            var lng = matchingSegment.StartLng + t * (matchingSegment.EndLng - matchingSegment.StartLng);

            report.Latitude = Math.Round(lat, 6);
            report.Longitude = Math.Round(lng, 6);
            report.Location = factory.CreatePoint(new Coordinate(report.Longitude, report.Latitude));

            report.Address = matchingSegment.IsKilometer
                ? $"{matchingSegment.Name} Km {number}, {matchingSegment.Neighborhood}"
                : $"{matchingSegment.Name} #{number}, {matchingSegment.Neighborhood}";
        }

        // Recalcular la urgencia de todos los reportes según la regla de recurrencia en ubicación:
        // Solo es Urgente (Alta) cuando existen 3 o más reportes en esa misma ubicación.
        var allReports = await db.Reports.ToListAsync();
        const double proximityThreshold = 0.0005;
        foreach (var rep in allReports)
        {
            var baseAddr = rep.Address?.Split(',')[0].Trim().ToLowerInvariant();
            var sameLocationCount = allReports.Count(other =>
                (Math.Abs(other.Latitude - rep.Latitude) <= proximityThreshold &&
                 Math.Abs(other.Longitude - rep.Longitude) <= proximityThreshold) ||
                (!string.IsNullOrEmpty(baseAddr) &&
                 other.Address != null &&
                 other.Address.ToLowerInvariant().StartsWith(baseAddr)));

            rep.Urgency = sameLocationCount >= 3
                ? UrgencyLevel.Alta
                : sameLocationCount == 2
                    ? UrgencyLevel.Media
                    : UrgencyLevel.Baja;
        }

        await db.SaveChangesAsync();
    }
}
