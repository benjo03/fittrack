using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

public static class RoleSeeder
{
    // Safe to run on every start: only the missing roles are inserted.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        var existing = await context.Roles.Select(role => role.Name).ToListAsync(cancellationToken);
        context.Roles.AddRange(AppRoles.All.Except(existing).Select(name => new Role { Name = name }));
        await context.SaveChangesAsync(cancellationToken);
    }
}
