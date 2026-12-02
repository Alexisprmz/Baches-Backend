using System.Text;
using System.Text.Json.Serialization;
using Baches.Api.Auth;
using Baches.Api.Data;
using Baches.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddHttpClient();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'DefaultConnection'.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite()));

var jwtSection = builder.Configuration.GetSection("Jwt");
builder.Services.Configure<JwtSettings>(jwtSection);
var jwtSettings = jwtSection.Get<JwtSettings>()
    ?? throw new InvalidOperationException("Falta la configuración 'Jwt'.");

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
builder.Services.AddSingleton<IPendingRegistrationStore, PendingRegistrationStore>();
builder.Services.AddScoped<IEmailService, EmailService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
    options.AddPolicy("web", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Baches API - Entregas 1 y 2",
        Version = "v1",
        Description = "API de gestión de reportes de baches para administradores y aplicación ciudadana."
    });

    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ingresa el token JWT obtenido en /api/auth/login.",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };

    options.AddSecurityDefinition("Bearer", scheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
});

var app = builder.Build();

var webRootPath = app.Environment.WebRootPath
    ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(Path.Combine(webRootPath, "uploads", "reports"));

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    try
    {
        db.Database.ExecuteSqlRaw(@"
            ALTER TABLE ""Citizens"" ADD COLUMN IF NOT EXISTS ""Colonia"" text;
            ALTER TABLE ""Citizens"" ADD COLUMN IF NOT EXISTS ""IsVerified"" boolean NOT NULL DEFAULT true;
            ALTER TABLE ""Citizens"" ADD COLUMN IF NOT EXISTS ""VerificationCode"" text;
            ALTER TABLE ""Reports"" ADD COLUMN IF NOT EXISTS ""DamageType"" text;
            ALTER TABLE ""Reports"" ADD COLUMN IF NOT EXISTS ""References"" text;
            ALTER TABLE ""Reports"" ADD COLUMN IF NOT EXISTS ""AssignedCrew"" text;
            ALTER TABLE ""Reports"" ADD COLUMN IF NOT EXISTS ""PhotoData"" bytea;
            ALTER TABLE ""Reports"" ADD COLUMN IF NOT EXISTS ""PhotoContentType"" text;
        ");
    }
    catch
    {
        // Ignored if columns already exist or sqlite in tests
    }
    await DbSeeder.SeedAsync(db);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("web");
app.UseResponseCompression();

var contentTypes = new FileExtensionContentTypeProvider();
contentTypes.Mappings[".heic"] = "image/heic";
contentTypes.Mappings[".heif"] = "image/heif";

app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = contentTypes });

app.MapGet("/uploads/reports/{fileName}", async (string fileName, AppDbContext db) =>
{
    var relativeUrl = $"/uploads/reports/{fileName}";
    var report = await db.Reports
        .AsNoTracking()
        .Where(r => r.PhotoUrl == relativeUrl && r.PhotoData != null)
        .Select(r => new { r.PhotoData, r.PhotoContentType })
        .FirstOrDefaultAsync();

    if (report?.PhotoData is null)
    {
        return Results.NotFound();
    }

    return Results.File(report.PhotoData, report.PhotoContentType ?? "image/jpeg");
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
