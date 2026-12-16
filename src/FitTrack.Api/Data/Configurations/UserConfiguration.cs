using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Username).IsRequired().HasMaxLength(FieldLengths.Username);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(FieldLengths.Email);
        builder.Property(x => x.PasswordHash).IsRequired().HasMaxLength(FieldLengths.PasswordHash);
        builder.Property(x => x.PasswordSalt).IsRequired().HasMaxLength(FieldLengths.PasswordSalt);
        builder.Property(x => x.FirstName).IsRequired().HasMaxLength(FieldLengths.PersonName);
        builder.Property(x => x.LastName).IsRequired().HasMaxLength(FieldLengths.PersonName);
        builder.Property(x => x.PhoneNumber).HasMaxLength(FieldLengths.PhoneNumber);
        builder.Property(x => x.Bio).HasMaxLength(FieldLengths.Bio);
        builder.Property(x => x.ProfileImagePath).HasMaxLength(FieldLengths.FilePath);
        builder.HasIndex(x => x.Username).IsUnique();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}
