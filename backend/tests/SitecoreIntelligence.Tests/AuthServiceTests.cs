using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Security;

namespace SitecoreIntelligence.Tests;

public class AuthServiceTests
{
    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static IConfiguration CreateConfig()
    {
        var mock = new Mock<IConfiguration>();
        mock.Setup(c => c["Jwt:SecretKey"]).Returns("TEST_ONLY_SIGNING_KEY_32_CHARS_LONG_12345");
        mock.Setup(c => c["Jwt:Issuer"]).Returns("SitecoreIntelligenceTest");
        mock.Setup(c => c["Jwt:Audience"]).Returns("SitecoreIntelligenceTestClients");
        mock.Setup(c => c["Jwt:ExpiryMinutes"]).Returns("60");
        return mock.Object;
    }

    [Fact]
    public async Task RegisterAndLogin_ValidCredentials_ReturnsJwtToken()
    {
        await using var db = CreateInMemoryDb();
        var jwtService = new JwtTokenService(CreateConfig());
        var authService = new AuthService(db, jwtService);

        var registered = await authService.RegisterAsync(new RegisterRequest(
            "marketer@example.com",
            "Jane Marketer",
            "StrongPass@123"
        ));

        Assert.NotNull(registered);
        Assert.Equal("marketer@example.com", registered.Email);

        var login = await authService.LoginAsync(new LoginRequest("marketer@example.com", "StrongPass@123"));
        Assert.NotNull(login);
        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        Assert.Equal("Jane Marketer", login.User.FullName);
    }

    [Fact]
    public async Task Login_InvalidPassword_ReturnsNull()
    {
        await using var db = CreateInMemoryDb();
        var jwtService = new JwtTokenService(CreateConfig());
        var authService = new AuthService(db, jwtService);

        await authService.RegisterAsync(new RegisterRequest(
            "analyst@example.com",
            "Alex Analyst",
            "StrongPass@123"
        ));

        var login = await authService.LoginAsync(new LoginRequest("analyst@example.com", "WrongPass!"));
        Assert.Null(login);
    }
}
