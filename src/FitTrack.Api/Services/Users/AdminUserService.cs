using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Users;

// Admin management of other users' accounts. The acting admin always comes from the token.
public sealed class AdminUserService(
    FitTrackDbContext context,
    IPasswordService passwordService,
    ITokenStateService tokenState,
    ICurrentUserService currentUser,
    ILogger<AdminUserService> logger) : IAdminUserService
{
    public async Task<PagedResult<AdminUserResponse>> ListAsync(
        PagedRequest paging,
        AdminUserFilter filter,
        CancellationToken cancellationToken)
    {
        var role = string.IsNullOrWhiteSpace(filter.Role) ? null : filter.Role.Trim();
        if (role is not null && !AppRoles.All.Contains(role))
        {
            throw new BusinessException(
                ValidationMessages.InvalidValue,
                new Dictionary<string, string[]> { ["role"] = [ValidationMessages.InvalidValue] });
        }

        var query = context.Users.AsNoTracking();
        if (role is not null)
        {
            query = query.Where(user => user.Role.Name == role);
        }

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(user =>
                user.Username.Contains(term)
                || user.FirstName.Contains(term)
                || user.LastName.Contains(term)
                || user.Email.Contains(term));
        }

        // Newest first, so an edited or new account is easy to find after the list reloads.
        return await query
            .OrderByDescending(user => user.CreatedAt)
            .ThenByDescending(user => user.Id)
            .Select(user => new AdminUserResponse(
                user.Id,
                user.Username,
                user.FirstName,
                user.LastName,
                user.Email,
                user.PhoneNumber,
                user.Bio,
                user.Role.Name,
                user.IsActive,
                user.CreatedAt,
                context.TrainerVerifications
                    .Where(verification => verification.TrainerId == user.Id)
                    .OrderByDescending(verification => verification.SubmittedAt)
                    .Select(verification => (TrainerVerificationStatus?)verification.Status)
                    .FirstOrDefault()))
            .ToPagedResultAsync(paging, cancellationToken);
    }

    public async Task<AdminUserResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(id, cancellationToken);
        return account.ToAdminResponse();
    }

    public async Task<AdminUserResponse> UpdateAsync(int id, AdminUpdateUserRequest request, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(id, cancellationToken);
        var user = account.User;
        var bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();

        // Registration requires a trainer bio, so an edit cannot remove it.
        if (account.Role == AppRoles.Trainer && bio is null)
        {
            throw new BusinessException(
                ValidationMessages.Required,
                new Dictionary<string, string[]> { ["bio"] = [ValidationMessages.Required] });
        }

        await EnsureEmailAvailableAsync(request.Email, user.Id, cancellationToken);

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Email = request.Email;
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber;
        user.Bio = bio;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another request can take the e-mail between the check and the update.
            await EnsureEmailAvailableAsync(request.Email, user.Id, cancellationToken);
            throw;
        }

        logger.LogInformation("Admin {AdminId} edited user {UserId}", currentUser.UserId, user.Id);
        return account.ToAdminResponse();
    }

    public async Task ChangePasswordAsync(int id, AdminChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(id, cancellationToken);
        var user = account.User;

        var password = passwordService.Hash(request.NewPassword);
        user.PasswordHash = password.Hash;
        user.PasswordSalt = password.Salt;
        // The user must log in again with the new password.
        user.TokenVersion++;
        await context.SaveChangesAsync(cancellationToken);
        tokenState.Update(user.Id, user.TokenVersion, user.IsActive);

        logger.LogInformation("Admin {AdminId} changed the password of user {UserId}", currentUser.UserId, user.Id);
    }

    public async Task<AdminUserResponse> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var adminId = currentUser.UserId;
        if (!isActive && id == adminId)
        {
            throw new BusinessException(AdminMessages.CannotDeactivateSelf);
        }

        var account = await GetAccountAsync(id, cancellationToken);
        var user = account.User;

        if (user.IsActive == isActive)
        {
            throw new BusinessException(isActive ? AdminMessages.AlreadyActive : AdminMessages.AlreadyInactive);
        }

        user.IsActive = isActive;
        if (!isActive)
        {
            // A new version also keeps old tokens dead after the account is activated again.
            user.TokenVersion++;
        }

        await context.SaveChangesAsync(cancellationToken);
        // Without this an existing token would keep working until the cached state expires.
        tokenState.Update(user.Id, user.TokenVersion, user.IsActive);

        logger.LogInformation(
            "Admin {AdminId} set user {UserId} to {State}",
            adminId,
            user.Id,
            isActive ? "active" : "inactive");
        return account.ToAdminResponse();
    }

    private async Task<UserAccount> GetAccountAsync(int id, CancellationToken cancellationToken) =>
        await context.FindAccountAsync(user => user.Id == id, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.NotFound);

    private async Task EnsureEmailAvailableAsync(string email, int userId, CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(user => user.Email == email && user.Id != userId, cancellationToken))
        {
            throw new ConflictException(
                ValidationMessages.EmailTaken,
                new Dictionary<string, string[]> { ["email"] = [ValidationMessages.EmailTaken] });
        }
    }
}
