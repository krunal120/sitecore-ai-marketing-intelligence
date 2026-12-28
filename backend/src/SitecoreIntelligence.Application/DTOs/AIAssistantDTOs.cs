using System.ComponentModel.DataAnnotations;

namespace SitecoreIntelligence.Application.DTOs;

public record AskAssistantRequest(
    [Required, MinLength(2), MaxLength(2000)] string Question,
    Guid? ConversationId = null,
    string? Preset = "last_30_days",
    Guid? SitecoreInstanceId = null
);

public record AIVisualizationDto(
    string Type, // bar, line, pie, table
    string Title,
    string XKey,
    string YKey,
    IReadOnlyList<Dictionary<string, object?>> Data
);

public record AIStructuredResponseDto(
    string Answer,
    string ReportingPeriod,
    IReadOnlyList<string> Insights,
    IReadOnlyList<string> Recommendations,
    AIVisualizationDto? Visualization,
    IReadOnlyList<string> DataSources,
    IReadOnlyList<string> Limitations,
    bool IsMockData,
    bool UsedOpenAI
);

public record AskAssistantResponse(
    Guid ConversationId,
    string ConversationTitle,
    Guid MessageId,
    AIStructuredResponseDto Response
);

public record AIConversationSummaryDto(
    Guid Id,
    string Title,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);

public record AIConversationMessageDto(
    Guid Id,
    string Role,
    string Content,
    AIStructuredResponseDto? StructuredResponse,
    DateTime CreatedAtUtc
);

public record AIConversationDetailDto(
    Guid Id,
    string Title,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<AIConversationMessageDto> Messages
);
