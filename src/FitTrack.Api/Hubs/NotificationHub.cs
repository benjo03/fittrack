using FitTrack.Api.Constants;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FitTrack.Api.Hubs;

// The server pushes; clients call nothing. The group comes from the validated token, never from an argument,
// so a user can only listen to their own notifications. The token goes through the same validation as every
// other endpoint, including the token version check.
[Authorize]
public sealed class NotificationHub(ICurrentUserService currentUser) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationConstants.GroupFor(currentUser.UserId));
        await base.OnConnectedAsync();
    }
}
