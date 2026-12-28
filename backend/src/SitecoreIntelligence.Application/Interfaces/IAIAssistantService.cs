using SitecoreIntelligence.Application.DTOs;

namespace SitecoreIntelligence.Application.Interfaces;

public interface IAIAssistantService
{
    Task<AskAssistantResponse> AskAsync(Guid userId, AskAssistantRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AIConversationSummaryDto>> GetConversationsAsync(Guid userId, CancellationToken ct = default);
    Task<AIConversationDetailDto?> GetConversationAsync(Guid userId, Guid conversationId, CancellationToken ct = default);
    Task<bool> DeleteConversationAsync(Guid userId, Guid conversationId, CancellationToken ct = default);
}
