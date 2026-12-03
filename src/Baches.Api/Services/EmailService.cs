using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Baches.Api.Services;

public interface IEmailService
{
    Task SendVerificationCodeAsync(string toEmail, string fullName, string code, CancellationToken cancellationToken = default);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, IHttpClientFactory httpClientFactory, ILogger<EmailService> logger)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendVerificationCodeAsync(string toEmail, string fullName, string code, CancellationToken cancellationToken = default)
    {
        toEmail = toEmail.Trim();
        fullName = string.IsNullOrWhiteSpace(fullName) ? "Ciudadano" : fullName.Trim();

        // 1. Envío a través del Webhook de n8n (prioritario)
        var webhookUrl = _config["Email:N8nWebhookUrl"]
            ?? Environment.GetEnvironmentVariable("N8N_WEBHOOK_URL")
            ?? "http://localhost:5678/webhook-test/baches-verification-code";

        var webhookSecret = _config["Email:N8nWebhookSecret"]
            ?? Environment.GetEnvironmentVariable("N8N_WEBHOOK_SECRET")
            ?? "CAMBIA_ESTE_SECRETO";

        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            // Intentar primero el endpoint activo de producción (/webhook/) para que funcione 24/7 sin pulsar "Listen for test event",
            // y si devuelve 404 reintentar con /webhook-test/ (o viceversa).
            var prodUrl = webhookUrl.Contains("/webhook-test/", StringComparison.OrdinalIgnoreCase)
                ? webhookUrl.Replace("/webhook-test/", "/webhook/", StringComparison.OrdinalIgnoreCase)
                : webhookUrl;

            var sentViaWebhook = await TrySendViaN8nAsync(prodUrl, webhookSecret, toEmail, fullName, code, cancellationToken);

            if (!sentViaWebhook && !string.Equals(prodUrl, webhookUrl, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Reintentando envío en URL de prueba de n8n: {TestUrl}", webhookUrl);
                sentViaWebhook = await TrySendViaN8nAsync(webhookUrl, webhookSecret, toEmail, fullName, code, cancellationToken);
            }

            if (sentViaWebhook)
            {
                return;
            }
        }

        // 2. Envío por Google Apps Script (HTTPS 443 usando tu propio Gmail)
        var appsScriptUrl = _config["Email:AppsScriptUrl"] ?? Environment.GetEnvironmentVariable("APPS_SCRIPT_URL");
        var appsScriptSecret = _config["Email:AppsScriptSecret"] ?? Environment.GetEnvironmentVariable("APPS_SCRIPT_SECRET") ?? "";
        if (!string.IsNullOrWhiteSpace(appsScriptUrl))
        {
            var sentViaAppsScript = await TrySendViaAppsScriptAsync(appsScriptUrl, appsScriptSecret, toEmail, fullName, code, cancellationToken);
            if (sentViaAppsScript)
            {
                return;
            }
        }

        // 3. Envío por API HTTPS de Brevo (recomendado en Render Free donde el puerto SMTP 587 está bloqueado)
        var brevoApiKey = _config["Email:BrevoApiKey"] ?? Environment.GetEnvironmentVariable("BREVO_API_KEY");
        var fromEmail = _config["Email:FromAddress"] ?? Environment.GetEnvironmentVariable("FROM_EMAIL") ?? "no-reply@sma.gob.mx";
        var fromName = _config["Email:FromName"] ?? "Baches SMA - Gobierno Municipal";

        if (!string.IsNullOrWhiteSpace(brevoApiKey))
        {
            var sentViaBrevo = await TrySendViaBrevoAsync(brevoApiKey, fromEmail, fromName, toEmail, fullName, code, cancellationToken);
            if (sentViaBrevo)
            {
                return;
            }
        }

        // 3. Fallback: Configuración SMTP directa (si se configuró)
        var smtpHost = _config["Email:SmtpHost"] ?? Environment.GetEnvironmentVariable("SMTP_HOST");
        var smtpPortStr = _config["Email:SmtpPort"] ?? Environment.GetEnvironmentVariable("SMTP_PORT") ?? "587";
        var smtpUser = _config["Email:SmtpUser"] ?? Environment.GetEnvironmentVariable("SMTP_USER");
        var smtpPass = _config["Email:SmtpPass"] ?? Environment.GetEnvironmentVariable("SMTP_PASS");
        var enableSsl = !bool.TryParse(_config["Email:EnableSsl"], out var ssl) || ssl;

        if (string.IsNullOrWhiteSpace(smtpHost))
        {
            return;
        }

        try
        {
            int port = int.TryParse(smtpPortStr, out var p) ? p : 587;
            using var client = new SmtpClient(smtpHost, port)
            {
                EnableSsl = enableSsl,
                Timeout = 10000
            };

            if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
            {
                client.Credentials = new System.Net.NetworkCredential(smtpUser, smtpPass);
            }

            var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Código de Verificación: {code} - Baches SMA",
                BodyEncoding = Encoding.UTF8,
                SubjectEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };

            mail.To.Add(new MailAddress(toEmail, fullName));
            mail.Body = BuildHtmlTemplate(fullName, code);

            await client.SendMailAsync(mail, cancellationToken);
            _logger.LogInformation("Correo enviado exitosamente a {ToEmail} por SMTP ({Host}:{Port})", toEmail, smtpHost, port);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo enviar el correo a {ToEmail} por SMTP ({Host}).", toEmail, smtpHost);
        }
    }

    private async Task<bool> TrySendViaN8nAsync(
        string url,
        string secret,
        string toEmail,
        string fullName,
        string code,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            if (!string.IsNullOrWhiteSpace(secret))
            {
                request.Headers.TryAddWithoutValidation("x-webhook-secret", secret);
            }

            request.Content = JsonContent.Create(new
            {
                email = toEmail,
                fullName,
                code
            });

            using var response = await client.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Webhook n8n ejecutado con éxito para {ToEmail} ({Url}). Respuesta: {Response}",
                    toEmail,
                    url,
                    responseBody);
                return true;
            }

            _logger.LogWarning(
                "El webhook de n8n ({Url}) respondió con código HTTP {StatusCode}: {Body}",
                url,
                (int)response.StatusCode,
                responseBody);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al invocar el webhook de n8n en {Url} para {ToEmail}", url, toEmail);
            return false;
        }
    }

    private async Task<bool> TrySendViaBrevoAsync(
        string apiKey,
        string fromEmail,
        string fromName,
        string toEmail,
        string fullName,
        string code,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            request.Headers.TryAddWithoutValidation("api-key", apiKey.Trim());
            request.Headers.TryAddWithoutValidation("accept", "application/json");

            request.Content = JsonContent.Create(new
            {
                sender = new { name = fromName, email = fromEmail },
                to = new[] { new { email = toEmail, name = fullName } },
                subject = $"Código de Verificación: {code} - Baches SMA",
                htmlContent = BuildHtmlTemplate(fullName, code)
            });

            using var response = await client.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Correo enviado exitosamente a {ToEmail} por API de Brevo.", toEmail);
                return true;
            }

            _logger.LogWarning(
                "La API de Brevo respondió con código HTTP {StatusCode} para {ToEmail}: {Body}",
                (int)response.StatusCode,
                toEmail,
                responseBody);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al enviar el correo por API de Brevo para {ToEmail}", toEmail);
            return false;
        }
    }

    private async Task<bool> TrySendViaAppsScriptAsync(
        string url,
        string secret,
        string toEmail,
        string fullName,
        string code,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(25);

            using var request = new HttpRequestMessage(HttpMethod.Post, url.Trim());
            request.Content = JsonContent.Create(new
            {
                secret,
                email = toEmail,
                fullName,
                code,
                subject = $"Código de Verificación: {code} - Baches SMA",
                htmlContent = BuildHtmlTemplate(fullName, code)
            });

            using var response = await client.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode && !responseBody.Contains("\"ok\":false", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Correo enviado exitosamente a {ToEmail} por Google Apps Script. Respuesta: {Response}", toEmail, responseBody);
                return true;
            }

            _logger.LogWarning(
                "Google Apps Script respondió HTTP {StatusCode} para {ToEmail}: {Body}",
                (int)response.StatusCode,
                toEmail,
                responseBody);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al invocar Google Apps Script para {ToEmail}", toEmail);
            return false;
        }
    }

    private static string BuildHtmlTemplate(string fullName, string code) => $@"
<!DOCTYPE html>
<html lang=""es"">
<head>
  <meta charset=""utf-8"">
  <title>Código de Verificación</title>
</head>
<body style=""font-family:Segoe UI,Roboto,Arial,sans-serif;background:#f1f5f9;padding:24px;"">
  <div style=""max-width:520px;margin:0 auto;background:#ffffff;border-radius:16px;border:1px solid #e2e8f0;overflow:hidden;"">
    <div style=""background:#0d53fc;color:#ffffff;padding:28px 24px;text-align:center;"">
      <h1 style=""margin:0;font-size:20px;"">SAN MIGUEL DE ALLENDE</h1>
      <p style=""margin:6px 0 0;font-size:13px;opacity:.9;"">Dirección de Infraestructura y Obras Públicas · Baches SMA</p>
    </div>
    <div style=""padding:32px 28px;text-align:center;color:#1e293b;"">
      <p style=""font-size:16px;font-weight:600;margin:0 0 12px;"">¡Hola, {fullName}!</p>
      <p style=""font-size:14px;color:#64748b;line-height:1.6;margin:0 0 24px;"">Gracias por registrarte en la plataforma ciudadana de reporte de baches. Para activar tu cuenta, ingresa el siguiente código en la app:</p>
      <div style=""display:inline-block;background:#eff6ff;border:2px dashed #3b82f6;border-radius:12px;padding:18px 24px;"">
        <span style=""font-size:34px;font-weight:800;letter-spacing:8px;color:#1d4ed8;font-family:monospace;"">{code}</span>
      </div>
      <p style=""font-size:12px;color:#94a3b8;margin-top:24px;"">Este código es válido por 15 minutos. Si no solicitaste este registro, ignora este mensaje.</p>
    </div>
    <div style=""background:#f8fafc;border-top:1px solid #e2e8f0;padding:16px;text-align:center;font-size:11px;color:#94a3b8;"">Gobierno Municipal de San Miguel de Allende, Guanajuato</div>
  </div>
</body>
</html>";
}
