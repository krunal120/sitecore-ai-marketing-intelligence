using System.ComponentModel.DataAnnotations;

namespace SitecoreIntelligence.Application.DTOs;

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Password
);

public record RegisterRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(2), MaxLength(120)] string FullName,
    [Required, MinLength(8)] string Password
);

public record UserDto(
    Guid Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc
);

public record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    UserDto User
);
