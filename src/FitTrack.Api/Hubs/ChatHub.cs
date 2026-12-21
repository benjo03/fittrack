using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FitTrack.Api.Hubs;

// Sending goes through the REST endpoint; the hub only lets a member join a conversation and receive its messages.
// The token goes through the same validation as every other endpoint, including the token version check.
[Authorize]
public sealed class ChatHub(IChatService chat) : Hub
{
    public async Task JoinConversation(int clientPlanId)
    {
        try
        {
            await chat.EnsureMemberAsync(clientPlanId, Context.ConnectionAborted);
        }
        catch (AppException exception)
        {
            throw new HubException(exception.Message);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ChatConstants.GroupFor(clientPlanId), Context.ConnectionAborted);
    }

    public Task LeaveConversation(int clientPlanId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ChatConstants.GroupFor(clientPlanId), Context.ConnectionAborted);
}
