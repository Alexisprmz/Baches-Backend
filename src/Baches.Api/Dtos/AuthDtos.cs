namespace Baches.Api.Dtos;

public record LoginRequest(string Email, string Password);

public record UserDto(Guid Id, string FullName, string Email, string Role);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);
