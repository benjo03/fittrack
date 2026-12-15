using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class ClientPlanStatusChangeConfiguration : IEntityTypeConfiguration<ClientPlanStatusChange>
{
    public void Configure(EntityTypeBuilder<ClientPlanStatusChange> builder)
    {
        builder.ToTable("ClientPlanStatusChanges");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(FieldLengths.Reason);
        builder.HasOne(x => x.ClientPlan).WithMany().HasForeignKey(x => x.ClientPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}
