using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Files;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Users;

public sealed class UserService(
    FitTrackDbContext context,
    IPasswordService passwordService,
    ITokenService tokenService,
    ITokenStateService tokenState,
    ICurrentUserService currentUser,
    IImageStorage imageStorage,
    ILogger<UserService> logger) : IUserService
{
    public async Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(cancellationToken);
        return account.User.ToResponse(account.Role, account.VerificationStatus);
    }

    public async Task<UserResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(cancellationToken);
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
        user.Gender = request.Gender;
        user.DateOfBirth = request.DateOfBirth;
        user.HeightCm = request.HeightCm;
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

        return user.ToResponse(account.Role, account.VerificationStatus);
    }

    public async Task<UserResponse> SetProfileImageAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(cancellationToken);
        var user = account.User;

        var oldPath = user.ProfileImagePath;
        var newPath = await imageStorage.SaveAsync(file, ImageConstants.ProfilesFolder, cancellationToken);
        user.ProfileImagePath = newPath;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // The database still points at the old image, so the file just written would stay behind unused.
            imageStorage.DeleteUploaded(newPath);
            throw;
        }

        if (oldPath is not null)
        {
            imageStorage.DeleteUploaded(oldPath);
        }

        return user.ToResponse(account.Role, account.VerificationStatus);
    }

    public async Task<StoredImage> GetProfileImageAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var path = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.ProfileImagePath)
            .SingleOrDefaultAsync(cancellationToken);

        if (path is null)
        {
            throw new NotFoundException(ValidationMessages.NoProfileImage);
        }

        return await imageStorage.OpenAsync(path, cancellationToken)
            ?? throw new NotFoundException(ValidationMessages.NoProfileImage);
    }

    public async Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var account = await GetAccountAsync(cancellationToken);
        var user = account.User;

        if (!passwordService.Verify(request.CurrentPassword, user.PasswordHash, user.PasswordSalt))
        {
            throw new BusinessException(
                ValidationMessages.WrongCurrentPassword,
                new Dictionary<string, string[]> { ["currentPassword"] = [ValidationMessages.WrongCurrentPassword] });
        }

        var password = passwordService.Hash(request.NewPassword);
        user.PasswordHash = password.Hash;
        user.PasswordSalt = password.Salt;
        user.TokenVersion++;
        await context.SaveChangesAsync(cancellationToken);
        tokenState.Update(user.Id, user.TokenVersion, user.IsActive);
        logger.LogInformation("User {UserId} changed the password", user.Id);

        var token = tokenService.Create(user.Id, account.Role, user.TokenVersion);
        return new AuthResponse(token.Value, token.ExpiresAtUtc, user.ToResponse(account.Role, account.VerificationStatus));
    }

    private async Task<UserAccount> GetAccountAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        return await context.FindAccountAsync(user => user.Id == userId, cancellationToken)
            ?? throw new NotFoundException(ErrorMessages.NotFound);
    }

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
