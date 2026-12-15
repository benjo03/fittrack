using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class HealthLogConfiguration : IEntityTypeConfiguration<HealthLog>
{
    public void Configure(EntityTypeBuilder<HealthLog> builder)
    {
        builder.ToTable("HealthLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.WeightKg).HasPrecision(ColumnPrecision.WeightPrecision, ColumnPrecision.WeightScale);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.UserId, x.Date }).IsUnique();
    }
}
