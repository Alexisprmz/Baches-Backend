namespace Baches.Api.Auth;

public class JwtSettings
{
    public string Issuer { get; set; } = "BachesApi";
    public string Audience { get; set; } = "BachesAdminWeb";
    public string Key { get; set; } = string.Empty;
    public int ExpirationHours { get; set; } = 8;
}
