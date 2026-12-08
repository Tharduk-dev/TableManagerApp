
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.Api.Controllers;

[ApiController]
[Authorize]
[Route(Endpoints.Chat.BasePath)]
public class ChatController(MCPClientService mcpClientService) : ControllerBase
{
    private readonly MCPClientService _mcpClientService = mcpClientService;

    [HttpPost(Endpoints.Chat.SendMessage)]
    public async Task<ActionResult<ChatResponse>> SendMessage([FromBody] ChatRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest("El mensaje no puede estar vacío.");

        // Reutilizar el JWT de esta petición, ya validado por [Authorize].
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization.ToString(), out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(authorization.Parameter))
            return Unauthorized();

        var response = await _mcpClientService.ChatAsync(request.Message, authorization.Parameter, cancellationToken);

        return Ok(new ChatResponse(response));
    }

    //Limpiar conversación
    [HttpDelete(Endpoints.Chat.ClearHistory)]
    public async Task<IActionResult> ClearHistory(
    CancellationToken cancellationToken)
    {
        await _mcpClientService.ClearConversationHistoryAsync(
            cancellationToken);

        return NoContent();
    }
}
