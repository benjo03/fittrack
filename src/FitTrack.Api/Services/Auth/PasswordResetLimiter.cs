using FitTrack.Api.Constants;
using FitTrack.Api.Options;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Auth;

// Limits are kept per e-mail address, whether or not an account exists, and are lost on restart.
// The lock makes reading and writing a counter one step, so parallel requests cannot pass a limit.
public sealed class PasswordResetLimiter(IMemoryCache cache, IOptions<BusinessRulesOptions> rules)
{
    private readonly Lock _gate = new();

    public bool TryStartRequest(string email)
    {
        var key = RequestKey(email);
        lock (_gate)
        {
            if (cache.TryGetValue(key, out _))
            {
                return false;
            }

            cache.Set(key, true, TimeSpan.FromSeconds(AuthConstants.ResetRequestIntervalSeconds));
            return true;
        }
    }

    // Counted before the code is checked. Returns the number of this attempt.
    public int RegisterAttempt(string email)
    {
        var key = AttemptKey(email);
        lock (_gate)
        {
            var attempt = cache.TryGetValue(key, out int previous) ? previous + 1 : 1;
            cache.Set(key, attempt, TimeSpan.FromMinutes(rules.Value.PasswordResetCodeExpiryMinutes));
            return attempt;
        }
    }

    public void ClearAttempts(string email)
    {
        lock (_gate)
        {
            cache.Remove(AttemptKey(email));
        }
    }

    private static string RequestKey(string email) => $"password-reset-request:{Normalize(email)}";

    private static string AttemptKey(string email) => $"password-reset-attempts:{Normalize(email)}";

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
