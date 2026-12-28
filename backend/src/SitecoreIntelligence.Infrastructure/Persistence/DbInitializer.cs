using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(
        AppDbContext context,
        bool isDevelopment,
        ILogger logger,
        CancellationToken ct = default)
    {
        await context.Database.MigrateAsync(ct);

        string[] defaultRoles = ["Admin", "Marketer", "Analyst", "Viewer"];
        foreach (var roleName in defaultRoles)
        {
            if (!await context.Roles.AnyAsync(r => r.Name == roleName, ct))
            {
                context.Roles.Add(new Role
                {
                    Name = roleName,
                    Description = $"{roleName} role for Sitecore AI Marketing Intelligence Platform"
                });
            }
        }
        await context.SaveChangesAsync(ct);

        if (isDevelopment && !await context.Users.AnyAsync(u => u.Email == "admin@sitecoreintel.local", ct))
        {
            var adminRole = await context.Roles.FirstAsync(r => r.Name == "Admin", ct);
            var adminUser = new User
            {
                Email = "admin@sitecoreintel.local",
                FullName = "Platform Administrator",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@12345!"),
                IsActive = true
            };
            adminUser.UserRoles.Add(new UserRole { User = adminUser, Role = adminRole });
            context.Users.Add(adminUser);
            await context.SaveChangesAsync(ct);
            logger.LogInformation("Seeded default local development administrator account: admin@sitecoreintel.local");
        }

        if (!await context.SitecoreInstances.AnyAsync(ct))
        {
            var defaultInstance = new SitecoreInstance
            {
                Name = isDevelopment ? "Local Mock Sitecore XP 10.5" : "Primary Sitecore XP 10.5",
                Description = isDevelopment
                    ? "Simulated Sitecore XP 10.5 instance for local development"
                    : "Production/Staging Sitecore XP 10.5 instance",
                Environment = isDevelopment ? SitecoreEnvironmentType.Development : SitecoreEnvironmentType.Staging,
                ProviderType = isDevelopment ? AnalyticsProviderType.Mock : AnalyticsProviderType.Sitecore,
                SitecoreVersion = "10.5",
                IsActive = true,
                IsDefault = true
            };

            defaultInstance.DataSources.Add(new DataSource { Name = "Sitecore Reporting DB", Type = DataSourceType.ReportingDb, IsReadOnly = true });
            defaultInstance.DataSources.Add(new DataSource { Name = "Sitecore Master DB", Type = DataSourceType.MasterDb, IsReadOnly = true });
            defaultInstance.DataSources.Add(new DataSource { Name = "Sitecore Web DB", Type = DataSourceType.WebDb, IsReadOnly = true });
            defaultInstance.DataSources.Add(new DataSource { Name = "Sitecore xConnect", Type = DataSourceType.XConnect, IsReadOnly = true });
            defaultInstance.DataSources.Add(new DataSource { Name = "Sitecore Reference Data", Type = DataSourceType.ReferenceData, IsReadOnly = true });

            context.SitecoreInstances.Add(defaultInstance);
            await context.SaveChangesAsync(ct);
        }
    }
}
