using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Users;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Auth;

public sealed class AuthService(
    FitTrackDbContext context,
    IPasswordService passwordService,
    ITokenService tokenService,
    ITokenStateService tokenState,
    ICurrentUserService currentUser,
    INotificationService notifications,
    ILogger<AuthService> logger) : IAuthService
{
    public Task<AuthResponse> RegisterClientAsync(RegisterClientRequest request, CancellationToken cancellationToken) =>
        RegisterAsync(request, AppRoles.Client, bio: null, cancellationToken);

    public Task<AuthResponse> RegisterTrainerAsync(RegisterTrainerRequest request, CancellationToken cancellationToken) =>
        RegisterAsync(request, AppRoles.Trainer, request.Bio.Trim(), cancellationToken);

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var account = await context.FindAccountAsync(user => user.Username == request.Username, cancellationToken);

        if (account is null)
        {
            // Spends the same time as a real check, so response times do not reveal which usernames exist.
            passwordService.Hash(request.Password);
        }

        if (account is null || !passwordService.Verify(request.Password, account.User.PasswordHash, account.User.PasswordSalt))
        {
            logger.LogInformation("Failed login attempt for username {Username}", request.Username);
            throw new BusinessException(ValidationMessages.WrongCredentials);
        }

        if (!account.User.IsActive)
        {
            throw new BusinessException(ValidationMessages.AccountDeactivated);
        }

        logger.LogInformation("User {UserId} logged in", account.User.Id);
        return CreateResponse(account.User, account.Role, account.VerificationStatus);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var user = await context.Users.SingleAsync(x => x.Id == userId, cancellationToken);

        user.TokenVersion++;
        await context.SaveChangesAsync(cancellationToken);
        tokenState.Update(user.Id, user.TokenVersion, user.IsActive);
        logger.LogInformation("User {UserId} logged out", user.Id);
    }

    private async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        string roleName,
        string? bio,
        CancellationToken cancellationToken)
    {
        await EnsureAvailableAsync(request.Username, request.Email, cancellationToken);

        var role = await context.Roles.SingleAsync(x => x.Name == roleName, cancellationToken);
        var password = passwordService.Hash(request.Password);
        var now = DateTime.UtcNow;

        var user = new User
        {
            Username = request.Username,
            Email = request.Email,
            PasswordHash = password.Hash,
            PasswordSalt = password.Salt,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber,
            RoleId = role.Id,
            Bio = bio,
            IsActive = true,
            CreatedAt = now,
        };
        context.Users.Add(user);

        TrainerVerificationStatus? verificationStatus = null;
        TrainerVerification? verification = null;
        if (roleName == AppRoles.Trainer)
        {
            verificationStatus = TrainerVerificationStatus.Pending;
            verification = new TrainerVerification
            {
                Trainer = user,
                Status = TrainerVerificationStatus.Pending,
                SubmittedAt = now,
            };
            context.TrainerVerifications.Add(verification);
        }

        // The admin notifications point at the verification, whose id exists only after the first save. Both saves
        // share one transaction, so there is never a trainer without a verification or a notification without a trainer.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            if (verification is not null)
            {
                await StageAdminNotificationsAsync(user, verification.Id, cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another registration can take the name between the check and the insert.
            notifications.DiscardStaged();
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
            await EnsureAvailableAsync(request.Username, request.Email, cancellationToken);
            throw;
        }

        await notifications.PushStagedAsync(cancellationToken);
        logger.LogInformation("User {UserId} registered with role {Role}", user.Id, roleName);
        return CreateResponse(user, roleName, verificationStatus);
    }

    // Every active admin hears about a new trainer who waits for a decision.
    private async Task StageAdminNotificationsAsync(User trainer, int verificationId, CancellationToken cancellationToken)
    {
        var adminIds = await context.Users
            .AsNoTracking()
            .Where(user => user.IsActive && user.Role.Name == AppRoles.Admin)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        var name = $"{trainer.FirstName} {trainer.LastName}";
        foreach (var adminId in adminIds)
        {
            notifications.Stage(
                adminId,
                NotificationType.TrainerAwaitsVerification,
                NotificationMessages.TrainerAwaitsVerificationTitle,
                NotificationMessages.TrainerAwaitsVerificationBody(name),
                verificationId);
        }
    }

    private async Task EnsureAvailableAsync(string username, string email, CancellationToken cancellationToken)
    {
        var taken = await context.Users
            .Where(user => user.Username == username || user.Email == email)
            .Select(user => new { user.Username, user.Email })
            .ToListAsync(cancellationToken);

        var errors = new Dictionary<string, string[]>();
        if (taken.Any(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)))
        {
            errors["username"] = [ValidationMessages.UsernameTaken];
        }

        if (taken.Any(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            errors["email"] = [ValidationMessages.EmailTaken];
        }

        if (errors.Count > 0)
        {
            throw new ConflictException(string.Join(" ", errors.Values.SelectMany(messages => messages)), errors);
        }
    }

    private AuthResponse CreateResponse(User user, string role, TrainerVerificationStatus? verificationStatus)
    {
        var token = tokenService.Create(user.Id, role, user.TokenVersion);
        return new AuthResponse(token.Value, token.ExpiresAtUtc, user.ToResponse(role, verificationStatus));
    }
}
