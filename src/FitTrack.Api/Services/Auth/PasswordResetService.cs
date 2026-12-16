using System.Globalization;
using System.Security.Cryptography;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Entities;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using FitTrack.Api.Services.Messaging;
using FitTrack.Contracts.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Auth;

public sealed class PasswordResetService(
    FitTrackDbContext context,
    IPasswordService passwordService,
    ITokenStateService tokenState,
    IEmailPublisher emailPublisher,
    PasswordResetLimiter limiter,
    IOptions<BusinessRulesOptions> rules,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    // Separates the salt from the hash in CodeHash. Base64 never contains it.
    private const char HashSeparator = '.';

    public async Task<ForgotPasswordResponse> RequestCodeAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        // Every outcome returns this same answer, so it does not reveal which e-mails are registered.
        var response = new ForgotPasswordResponse(ValidationMessages.ResetCodeRequested);
        var user = await context.Users
            .Where(x => x.Email == request.Email)
            .Select(x => new { x.Id, x.Email, x.FirstName, x.IsActive })
            .SingleOrDefaultAsync(cancellationToken);

        // The database treats some spellings of an address as equal, so limits use the stored one.
        if (!limiter.TryStartRequest(user?.Email ?? request.Email))
        {
            return response;
        }

        var code = RandomNumberGenerator
            .GetInt32(0, AuthConstants.ResetCodeUpperBound)
            .ToString(AuthConstants.ResetCodeFormat, CultureInfo.InvariantCulture);

        // Hashed for every address, so known and unknown e-mails cost about the same time.
        var hashed = passwordService.Hash(code);
        if (user is not { IsActive: true })
        {
            return response;
        }

        var now = DateTime.UtcNow;
        var windowStart = now.AddHours(-AuthConstants.ResetCodeLimitWindowHours);
        var recentCodes = await context.PasswordResetCodes
            .CountAsync(x => x.UserId == user.Id && x.CreatedAt > windowStart, cancellationToken);
        if (recentCodes >= AuthConstants.ResetCodeLimitPerWindow)
        {
            logger.LogWarning("Password reset code limit reached for user {UserId}", user.Id);
            return response;
        }

        await CancelOpenCodesAsync(user.Id, now, cancellationToken);
        context.PasswordResetCodes.Add(new PasswordResetCode
        {
            UserId = user.Id,
            CodeHash = $"{hashed.Salt}{HashSeparator}{hashed.Hash}",
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(rules.Value.PasswordResetCodeExpiryMinutes),
        });
        await context.SaveChangesAsync(cancellationToken);
        limiter.ClearAttempts(user.Email);

        await SendCodeAsync(user.Id, user.Email, user.FirstName, code, cancellationToken);
        return response;
    }

    public async Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await context.Users
            .SingleOrDefaultAsync(x => x.Email == request.Email, cancellationToken);
        var limitKey = user?.Email ?? request.Email;
        var attempt = limiter.RegisterAttempt(limitKey);
        if (attempt > AuthConstants.ResetCodeMaxAttempts)
        {
            throw InvalidCode();
        }

        var now = DateTime.UtcNow;
        var resetCode = user is not { IsActive: true }
            ? null
            : await context.PasswordResetCodes
                .Where(x => x.UserId == user.Id && x.UsedAt == null && x.ExpiresAt > now)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

        if (user is null || resetCode is null)
        {
            passwordService.Hash(request.Code);
            throw InvalidCode();
        }

        var parts = resetCode.CodeHash.Split(HashSeparator);
        if (!passwordService.Verify(request.Code, parts[1], parts[0]))
        {
            if (attempt == AuthConstants.ResetCodeMaxAttempts)
            {
                resetCode.UsedAt = now;
                await context.SaveChangesAsync(cancellationToken);
                logger.LogWarning("Password reset code of user {UserId} cancelled after too many wrong tries", user.Id);
            }

            throw InvalidCode();
        }

        var password = passwordService.Hash(request.NewPassword);
        user.PasswordHash = password.Hash;
        user.PasswordSalt = password.Salt;
        user.TokenVersion++;
        resetCode.UsedAt = now;
        await context.SaveChangesAsync(cancellationToken);
        tokenState.Update(user.Id, user.TokenVersion, user.IsActive);
        limiter.ClearAttempts(limitKey);
        logger.LogInformation("User {UserId} reset the password", user.Id);
    }

    private static BusinessException InvalidCode() => new(ValidationMessages.InvalidResetCode);

    // Only the newest code of a user can be used. The caller saves the change.
    private async Task CancelOpenCodesAsync(int userId, DateTime now, CancellationToken cancellationToken)
    {
        var openCodes = await context.PasswordResetCodes
            .Where(x => x.UserId == userId && x.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var openCode in openCodes)
        {
            openCode.UsedAt = now;
        }
    }

    private async Task SendCodeAsync(
        int userId,
        string email,
        string firstName,
        string code,
        CancellationToken cancellationToken)
    {
        var message = new EmailMessage(
            email,
            EmailTexts.PasswordResetSubject,
            EmailTexts.PasswordResetBody(firstName, code, rules.Value.PasswordResetCodeExpiryMinutes));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(AuthConstants.EmailPublishTimeoutSeconds));
        try
        {
            await emailPublisher.PublishAsync(message, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An error response here would happen only for registered e-mails, so the failure is only logged.
            logger.LogError(exception, "Password reset e-mail for user {UserId} could not be published", userId);
        }
    }
}
