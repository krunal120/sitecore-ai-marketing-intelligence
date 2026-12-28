using Microsoft.EntityFrameworkCore;
using SitecoreIntelligence.Domain.Entities;

namespace SitecoreIntelligence.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<SitecoreInstance> SitecoreInstances => Set<SitecoreInstance>();
    public DbSet<DataSource> DataSources => Set<DataSource>();
    public DbSet<DataSourceHealth> DataSourceHealthChecks => Set<DataSourceHealth>();
    public DbSet<AnalyticsSyncHistory> AnalyticsSyncHistory => Set<AnalyticsSyncHistory>();

    public DbSet<MarketingInsight> MarketingInsights => Set<MarketingInsight>();
    public DbSet<MarketingOpportunity> MarketingOpportunities => Set<MarketingOpportunity>();
    public DbSet<AIConversation> AIConversations => Set<AIConversation>();
    public DbSet<AIConversationMessage> AIConversationMessages => Set<AIConversationMessage>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Email).HasMaxLength(256).IsRequired();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.RoleId });
            entity.HasOne(e => e.User).WithMany(u => u.UserRoles).HasForeignKey(e => e.UserId);
            entity.HasOne(e => e.Role).WithMany(r => r.UserRoles).HasForeignKey(e => e.RoleId);
        });

        modelBuilder.Entity<SitecoreInstance>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
            entity.Property(e => e.SitecoreVersion).HasMaxLength(32);
        });

        modelBuilder.Entity<DataSource>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
            entity.HasOne(e => e.SitecoreInstance)
                .WithMany(s => s.DataSources)
                .HasForeignKey(e => e.SitecoreInstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DataSourceHealth>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CheckedAtUtc);
            entity.HasOne(e => e.DataSource)
                .WithMany(d => d.HealthChecks)
                .HasForeignKey(e => e.DataSourceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AnalyticsSyncHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.StartedAtUtc);
            entity.HasOne(e => e.SitecoreInstance)
                .WithMany(s => s.SyncHistory)
                .HasForeignKey(e => e.SitecoreInstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MarketingInsight>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.SitecoreInstanceId, e.GeneratedAtUtc });
            entity.Property(e => e.Title).HasMaxLength(300).IsRequired();
        });

        modelBuilder.Entity<MarketingOpportunity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.SitecoreInstanceId, e.Status });
            entity.Property(e => e.ProblemIdentified).HasMaxLength(300).IsRequired();
        });

        modelBuilder.Entity<AIConversation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.SitecoreInstanceId, e.UserId });
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<AIConversationMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CreatedAtUtc);
            entity.Property(e => e.Action).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<ApplicationSetting>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Key).IsUnique();
            entity.Property(e => e.Key).HasMaxLength(150).IsRequired();
        });
    }
}
