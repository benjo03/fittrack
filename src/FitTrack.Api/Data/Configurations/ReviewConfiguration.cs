using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public const string RatingCheckName = "CK_Reviews_Rating";

    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews", table => table.HasCheckConstraint(
            RatingCheckName,
            $"[Rating] BETWEEN {ReviewRatingLimits.Min} AND {ReviewRatingLimits.Max}"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Comment).HasMaxLength(FieldLengths.Comment);
        builder.HasOne(x => x.ClientPlan).WithMany().HasForeignKey(x => x.ClientPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ClientPlanId).IsUnique();
    }
}
