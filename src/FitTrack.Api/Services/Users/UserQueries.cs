using System.Linq.Expressions;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Users;

public sealed record UserAccount(User User, string Role, TrainerVerificationStatus? VerificationStatus);

public static class UserQueries
{
    // Loads the user, the role name and the latest verification status in one query.
    public static Task<UserAccount?> FindAccountAsync(
        this FitTrackDbContext context,
        Expression<Func<User, bool>> predicate,
        CancellationToken cancellationToken) =>
        context.Users
            .Where(predicate)
            .Select(user => new UserAccount(
                user,
                user.Role.Name,
                context.TrainerVerifications
                    .Where(verification => verification.TrainerId == user.Id)
                    .OrderByDescending(verification => verification.SubmittedAt)
                    .Select(verification => (TrainerVerificationStatus?)verification.Status)
                    .FirstOrDefault()))
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
}
