using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class ClientPlanConfiguration : IEntityTypeConfiguration<ClientPlan>
{
    public void Configure(EntityTypeBuilder<ClientPlan> builder)
    {
        builder.ToTable("ClientPlans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CancellationReason).HasMaxLength(FieldLengths.Reason);
        builder.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PersonalPlan).WithMany().HasForeignKey(x => x.PersonalPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CancelledBy).WithMany().HasForeignKey(x => x.CancelledById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        // Two requests that change the same purchase at once: the second save finds a changed status and fails.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.HasIndex(x => new { x.ClientId, x.PlanId })
            .IsUnique()
            .HasFilter($"[Status] IN ({(int)ClientPlanStatus.Pending}, {(int)ClientPlanStatus.Confirmed})");
    }
}
