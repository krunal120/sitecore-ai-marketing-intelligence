using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AIAssistantController : ControllerBase
{
    private readonly IAIAssistantService _aiService;

    public AIAssistantController(IAIAssistantService aiService)
    {
        _aiService = aiService;
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(sub, out var id) ? id : throw new UnauthorizedAccessException();
    }

    [HttpPost("ask")]
    [ProducesResponseType(typeof(AskAssistantResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Ask([FromBody] AskAssistantRequest request, CancellationToken ct)
    {
        var response = await _aiService.AskAsync(GetUserId(), request, ct);
        return Ok(response);
    }

    [HttpGet("conversations")]
    [ProducesResponseType(typeof(IReadOnlyList<AIConversationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConversations(CancellationToken ct)
    {
        return Ok(await _aiService.GetConversationsAsync(GetUserId(), ct));
    }

    [HttpGet("conversations/{id:guid}")]
    [ProducesResponseType(typeof(AIConversationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConversation(Guid id, CancellationToken ct)
    {
        var detail = await _aiService.GetConversationAsync(GetUserId(), id, ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpDelete("conversations/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteConversation(Guid id, CancellationToken ct)
    {
        var deleted = await _aiService.DeleteConversationAsync(GetUserId(), id, ct);
        return deleted ? NoContent() : NotFound();
    }
}
