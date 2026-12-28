using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Domain.Entities;

public class MarketingInsight
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SitecoreInstanceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SupportingAnalyticsJson { get; set; } = "{}";
    public string ReportingPeriod { get; set; } = string.Empty;
    public string ComparisonPeriod { get; set; } = string.Empty;
    public string BusinessImpact { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public InsightPriority Priority { get; set; } = InsightPriority.Medium;
    public double Confidence { get; set; }
    public bool IsMockData { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
}

public class MarketingOpportunity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SitecoreInstanceId { get; set; }
    public string ProblemIdentified { get; set; } = string.Empty;
    public string SupportingAnalyticsJson { get; set; } = "{}";
    public string PotentialBusinessImpact { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public InsightPriority Priority { get; set; } = InsightPriority.Medium;
    public double Confidence { get; set; }
    public OpportunityStatus Status { get; set; } = OpportunityStatus.New;
    public bool IsMockData { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
}

public class AIConversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SitecoreInstanceId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = "New Conversation";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<AIConversationMessage> Messages { get; set; } = new List<AIConversationMessage>();
}

public class AIConversationMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public AIConversation Conversation { get; set; } = null!;

    public string Role { get; set; } = "user"; // user, assistant, tool
    public string Content { get; set; } = string.Empty;
    public string? StructuredResponseJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public Guid? SitecoreInstanceId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Resource { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ApplicationSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
