namespace Baches.Api.Services;

public interface IFileStorage
{
    /// <summary>
    /// Guarda una imagen de evidencia y devuelve su ruta relativa pública
    /// (por ejemplo, `/uploads/reports/archivo.jpg`).
    /// </summary>
    Task<string> SaveReportPhotoAsync(IFormFile file, CancellationToken cancellationToken = default);
}

public class LocalFileStorage : IFileStorage
{
    private const long MaxPhotoBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic"
    };

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LocalFileStorage> _logger;

    public LocalFileStorage(IWebHostEnvironment environment, ILogger<LocalFileStorage> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<string> SaveReportPhotoAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
        {
            throw new InvalidOperationException("La imagen está vacía.");
        }

        if (file.Length > MaxPhotoBytes)
        {
            throw new InvalidOperationException("La imagen supera el límite de 10 MB.");
        }

        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El archivo adjunto debe ser una imagen.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            extension = ".jpg";
        }

        var webRoot = _environment.WebRootPath
            ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var folder = Path.Combine(webRoot, "uploads", "reports");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var destination = Path.Combine(folder, fileName);

        await using var stream = System.IO.File.Create(destination);
        await file.CopyToAsync(stream, cancellationToken);

        _logger.LogInformation("Evidencia guardada en {Path}", destination);

        return $"/uploads/reports/{fileName}";
    }
}
