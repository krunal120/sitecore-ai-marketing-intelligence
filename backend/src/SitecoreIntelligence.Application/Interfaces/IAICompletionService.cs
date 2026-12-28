namespace SitecoreIntelligence.Application.Interfaces;

public interface IAICompletionService
{
    bool IsConfigured { get; }
    Task<string?> CompleteAsync(string systemPrompt, string userPrompt, bool expectJson = true, CancellationToken ct = default);
}
