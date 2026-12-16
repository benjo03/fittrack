namespace FitTrack.Api.Services.CurrentUser;

// The only source of "who is calling": the id and role always come from the validated token, never from the request.
public interface ICurrentUserService
{
    bool IsAuthenticated { get; }

    // Throws when there is no authenticated user. Endpoints that read it are protected by [Authorize].
    int UserId { get; }

    string? Role { get; }

    bool IsInRole(string role);
}
