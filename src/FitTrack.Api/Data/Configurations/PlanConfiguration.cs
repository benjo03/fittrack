using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.Property(x => x.Description).HasMaxLength(FieldLengths.Description);
        builder.Property(x => x.ImagePath).HasMaxLength(FieldLengths.FilePath);
        builder.Property(x => x.Price).HasPrecision(ColumnPrecision.MoneyPrecision, ColumnPrecision.MoneyScale);
        builder.HasOne(x => x.Trainer).WithMany().HasForeignKey(x => x.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SplitType).WithMany().HasForeignKey(x => x.SplitTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SourcePlan).WithMany().HasForeignKey(x => x.SourcePlanId).OnDelete(DeleteBehavior.Restrict);
    }
}
