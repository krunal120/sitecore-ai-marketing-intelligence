using Microsoft.EntityFrameworkCore;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Infrastructure.Persistence;

namespace SitecoreIntelligence.Infrastructure.Security;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;

    public AuthService(AppDbContext dbContext, IJwtTokenService jwtTokenService)
    {
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _dbContext.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.IsActive, ct);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        user.LastLoginAtUtc = DateTime.UtcNow;
        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id,
            Action = "UserLogin",
            Resource = "Auth",
            Details = $"User {user.Email} logged in."
        });
        await _dbContext.SaveChangesAsync(ct);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var (token, expiresAt) = _jwtTokenService.GenerateToken(user.Id, user.Email, user.FullName, roles);

        return new LoginResponse(
            token,
            expiresAt,
            new UserDto(user.Id, user.Email, user.FullName, roles, user.CreatedAtUtc, user.LastLoginAtUtc)
        );
    }

    public async Task<UserDto?> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _dbContext.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
        {
            return null;
        }

        var viewerRole = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == "Viewer", ct);
        var user = new User
        {
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = true
        };

        if (viewerRole is not null)
        {
            user.UserRoles.Add(new UserRole { User = user, Role = viewerRole });
        }

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(ct);

        var roles = viewerRole is not null ? new[] { viewerRole.Name } : Array.Empty<string>();
        return new UserDto(user.Id, user.Email, user.FullName, roles, user.CreatedAtUtc, user.LastLoginAtUtc);
    }

    public async Task<UserDto?> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);

        if (user is null) return null;

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        return new UserDto(user.Id, user.Email, user.FullName, roles, user.CreatedAtUtc, user.LastLoginAtUtc);
    }
}
