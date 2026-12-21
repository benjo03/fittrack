using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class WorkoutLogStatusChangeConfiguration : IEntityTypeConfiguration<WorkoutLogStatusChange>
{
    public void Configure(EntityTypeBuilder<WorkoutLogStatusChange> builder)
    {
        builder.ToTable("WorkoutLogStatusChanges");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(FieldLengths.Reason);
        builder.HasOne(x => x.WorkoutLog).WithMany().HasForeignKey(x => x.WorkoutLogId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}
