using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

public static class UserSeeder
{
    // Adds the demo accounts that are missing. An account whose username or e-mail is taken is left alone.
    public static async Task SeedAsync(
        FitTrackDbContext context,
        IPasswordService passwordService,
        CancellationToken cancellationToken)
    {
        var usernames = SeedAccounts.All.Select(account => account.Username).ToList();
        var emails = SeedAccounts.All.Select(account => account.Email).ToList();
        var existing = await context.Users
            .Where(user => usernames.Contains(user.Username) || emails.Contains(user.Email))
            .ToListAsync(cancellationToken);
        var missing = SeedAccounts.All
            .Where(account => !existing.Any(user =>
                string.Equals(user.Username, account.Username, StringComparison.OrdinalIgnoreCase)
                || string.Equals(user.Email, account.Email, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        var roles = await context.Roles.ToDictionaryAsync(role => role.Name, cancellationToken);
        var now = DateTime.UtcNow;
        var users = missing.ToDictionary(account => account.Username, account => CreateUser(account, roles[account.Role], passwordService, now));
        context.Users.AddRange(users.Values);

        var reviewer = users.GetValueOrDefault(SeedAccounts.ReviewerUsername)
            ?? existing.SingleOrDefault(user => user.Username == SeedAccounts.ReviewerUsername);

        foreach (var account in missing.Where(account => account.Verification is not null))
        {
            var reviewed = account.Verification != TrainerVerificationStatus.Pending;
            context.TrainerVerifications.Add(new TrainerVerification
            {
                Trainer = users[account.Username],
                Status = account.Verification!.Value,
                SubmittedAt = now,
                ReviewedBy = reviewed ? reviewer : null,
                ReviewedAt = reviewed ? now : null,
                RejectionReason = account.RejectionReason,
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static User CreateUser(SeedAccount account, Role role, IPasswordService passwordService, DateTime now)
    {
        var password = passwordService.Hash(SeedAccounts.Password);
        return new User
        {
            Username = account.Username,
            Email = account.Email,
            PasswordHash = password.Hash,
            PasswordSalt = password.Salt,
            FirstName = account.FirstName,
            LastName = account.LastName,
            PhoneNumber = account.PhoneNumber,
            Role = role,
            Gender = account.Gender,
            DateOfBirth = account.DateOfBirth,
            HeightCm = account.HeightCm,
            Bio = account.Bio,
            ProfileImagePath = account.ImagePath,
            IsActive = account.IsActive,
            CreatedAt = now,
        };
    }
}
