using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

public static class CatalogSeeder
{
    // Fills an empty catalog only, so later renames and deletes by the admin survive a restart.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        if (await context.SplitTypes.AnyAsync(cancellationToken)
            || await context.MuscleGroups.AnyAsync(cancellationToken)
            || await context.EquipmentTypes.AnyAsync(cancellationToken)
            || await context.Exercises.AnyAsync(cancellationToken))
        {
            return;
        }

        var muscleGroups = SeedCatalog.MuscleGroups.ToDictionary(name => name, name => new MuscleGroup { Name = name });
        var equipmentTypes = SeedCatalog.EquipmentTypes.ToDictionary(name => name, name => new EquipmentType { Name = name });

        context.SplitTypes.AddRange(SeedCatalog.SplitTypes.Select(name => new SplitType { Name = name }));
        context.MuscleGroups.AddRange(muscleGroups.Values);
        context.EquipmentTypes.AddRange(equipmentTypes.Values);
        context.Exercises.AddRange(SeedCatalog.Exercises.Select(exercise => new Exercise
        {
            Name = exercise.Name,
            MuscleGroup = muscleGroups[exercise.MuscleGroup],
            EquipmentType = equipmentTypes[exercise.Equipment],
            Description = exercise.Description,
            ImagePath = $"exercises/{exercise.ImageKey}.png",
        }));

        await context.SaveChangesAsync(cancellationToken);
    }
}
