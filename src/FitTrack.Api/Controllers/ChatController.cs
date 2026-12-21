using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Chat;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = $"{AppRoles.Trainer},{AppRoles.Client}")]
[Route(ApiRoutes.Chat)]
public sealed class ChatController(IChatService service) : ControllerBase
{
    [HttpGet("conversations")]
    public async Task<ActionResult<PagedResult<ConversationResponse>>> ListConversations(
        [FromQuery] PagedRequest paging,
        CancellationToken cancellationToken) =>
        await service.ListConversationsAsync(paging, cancellationToken);

    [HttpGet("conversations/{clientPlanId:int}")]
    public async Task<ActionResult<ConversationResponse>> GetConversation(int clientPlanId, CancellationToken cancellationToken) =>
        await service.GetConversationAsync(clientPlanId, cancellationToken);

    [HttpGet("conversations/{clientPlanId:int}/messages")]
    public async Task<ActionResult<PagedResult<MessageResponse>>> ListMessages(
        int clientPlanId,
        [FromQuery] PagedRequest paging,
        CancellationToken cancellationToken) =>
        await service.ListMessagesAsync(clientPlanId, paging, cancellationToken);

    [HttpPost("conversations/{clientPlanId:int}/messages")]
    public async Task<ActionResult<MessageResponse>> Send(
        int clientPlanId,
        SendMessageRequest request,
        CancellationToken cancellationToken) =>
        await service.SendAsync(clientPlanId, request, cancellationToken);

    [HttpPost("conversations/{clientPlanId:int}/read")]
    public async Task<IActionResult> MarkRead(int clientPlanId, CancellationToken cancellationToken)
    {
        await service.MarkReadAsync(clientPlanId, cancellationToken);
        return NoContent();
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadCountResponse>> UnreadCount(CancellationToken cancellationToken) =>
        await service.UnreadCountAsync(cancellationToken);
}
