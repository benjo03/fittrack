using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    public void Configure(EntityTypeBuilder<Exercise> builder)
    {
        builder.ToTable("Exercises");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.Property(x => x.Description).HasMaxLength(FieldLengths.Description);
        builder.Property(x => x.ImagePath).HasMaxLength(FieldLengths.FilePath);
        builder.HasOne(x => x.MuscleGroup).WithMany().HasForeignKey(x => x.MuscleGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.EquipmentType).WithMany().HasForeignKey(x => x.EquipmentTypeId).OnDelete(DeleteBehavior.Restrict);
        // Catalog names are unique among the exercises that are not deleted. Custom names are unique per creator (next index).
        builder.HasIndex(x => x.Name).IsUnique().HasFilter("[IsCustom] = 0 AND [IsDeleted] = 0");
        // A creator has each custom name once. The index compares rows of one creator only, so a refusal never
        // says anything about another user's exercises.
        builder.HasIndex(x => new { x.CreatedById, x.Name }).IsUnique().HasFilter("[IsCustom] = 1 AND [IsDeleted] = 0");
        builder.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
    }
}
