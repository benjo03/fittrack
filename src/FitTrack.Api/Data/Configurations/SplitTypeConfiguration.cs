using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class SplitTypeConfiguration : IEntityTypeConfiguration<SplitType>
{
    public void Configure(EntityTypeBuilder<SplitType> builder)
    {
        builder.ToTable("SplitTypes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(FieldLengths.Name);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
