namespace FitTrack.Api.Services.Auth;

// Answers whether a validated token still belongs to an active user and has not been logged out.
public interface ITokenStateService
{
    Task<bool> IsCurrentAsync(int userId, int tokenVersion, CancellationToken cancellationToken);

    // Called after the token version was changed and saved.
    void Update(int userId, int tokenVersion, bool isActive);
}
