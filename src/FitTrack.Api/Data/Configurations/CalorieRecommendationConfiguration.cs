using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class CalorieRecommendationConfiguration : IEntityTypeConfiguration<CalorieRecommendation>
{
    public void Configure(EntityTypeBuilder<CalorieRecommendation> builder)
    {
        builder.ToTable("CalorieRecommendations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Explanation).IsRequired().HasMaxLength(FieldLengths.Explanation);
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.UserId, x.GeneratedAt });
    }
}
