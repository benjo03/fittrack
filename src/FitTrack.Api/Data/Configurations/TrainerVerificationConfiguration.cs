using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class TrainerVerificationConfiguration : IEntityTypeConfiguration<TrainerVerification>
{
    public void Configure(EntityTypeBuilder<TrainerVerification> builder)
    {
        builder.ToTable("TrainerVerifications");
        builder.HasKey(x => x.Id);
        // Two admins deciding at the same time: the second update finds a changed status and fails.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.Property(x => x.RejectionReason).HasMaxLength(FieldLengths.Reason);
        builder.HasOne(x => x.Trainer).WithMany().HasForeignKey(x => x.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ReviewedBy).WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.TrainerId, "IX_TrainerVerifications_TrainerId");
        builder.HasIndex(x => x.TrainerId, "UX_TrainerVerifications_TrainerId_Pending")
            .IsUnique()
            .HasFilter($"[Status] = {(int)TrainerVerificationStatus.Pending}");
    }
}
