using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Services.Auth;

public sealed class TokenStateService(FitTrackDbContext context, IMemoryCache cache) : ITokenStateService
{
    private sealed record TokenState(int TokenVersion, bool IsActive);

    public async Task<bool> IsCurrentAsync(int userId, int tokenVersion, CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue(CacheKey(userId), out TokenState? state))
        {
            var loaded = await context.Users
                .Where(user => user.Id == userId)
                .Select(user => new TokenState(user.TokenVersion, user.IsActive))
                .SingleOrDefaultAsync(cancellationToken);

            if (loaded is null)
            {
                return false;
            }

            // A logout can finish while this request is reading, so a newer cached version wins.
            state = cache.TryGetValue(CacheKey(userId), out TokenState? newer) && newer!.TokenVersion > loaded.TokenVersion
                ? newer
                : Store(userId, loaded);
        }

        return state!.IsActive && state.TokenVersion == tokenVersion;
    }

    public void Update(int userId, int tokenVersion, bool isActive) => Store(userId, new TokenState(tokenVersion, isActive));

    private static string CacheKey(int userId) => $"token-state:{userId}";

    private TokenState Store(int userId, TokenState state) =>
        cache.Set(CacheKey(userId), state, TimeSpan.FromSeconds(AuthConstants.TokenStateCacheSeconds));
}
