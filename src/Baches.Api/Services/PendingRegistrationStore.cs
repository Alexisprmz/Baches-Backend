using System.Collections.Concurrent;

namespace Baches.Api.Services;

public record PendingCitizenRegistration(
    string FullName,
    string Email,
    string Phone,
    string? Colonia,
    string PasswordHash,
    string Code,
    DateTime ExpiresAtUtc);

public interface IPendingRegistrationStore
{
    void Save(PendingCitizenRegistration registration);
    PendingCitizenRegistration? Get(string email);
    bool Remove(string email);
}

public class PendingRegistrationStore : IPendingRegistrationStore
{
    private readonly ConcurrentDictionary<string, PendingCitizenRegistration> _pending =
        new(StringComparer.OrdinalIgnoreCase);

    public void Save(PendingCitizenRegistration registration)
    {
        PurgeExpired();
        _pending[registration.Email.Trim().ToLowerInvariant()] = registration;
    }

    public PendingCitizenRegistration? Get(string email)
    {
        var key = email.Trim().ToLowerInvariant();
        if (_pending.TryGetValue(key, out var item))
        {
            if (item.ExpiresAtUtc > DateTime.UtcNow)
            {
                return item;
            }
            _pending.TryRemove(key, out _);
        }
        return null;
    }

    public bool Remove(string email) =>
        _pending.TryRemove(email.Trim().ToLowerInvariant(), out _);

    private void PurgeExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var kvp in _pending)
        {
            if (kvp.Value.ExpiresAtUtc <= now)
            {
                _pending.TryRemove(kvp.Key, out _);
            }
        }
    }
}
