using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FitTrack.Api.Data.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(ColumnPrecision.MoneyPrecision, ColumnPrecision.MoneyScale);
        builder.Property(x => x.RefundedAmount).HasPrecision(ColumnPrecision.MoneyPrecision, ColumnPrecision.MoneyScale);
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(FieldLengths.CurrencyCode);
        builder.Property(x => x.ExternalPaymentId).HasMaxLength(FieldLengths.ExternalId);
        builder.Property(x => x.ExternalRefundId).HasMaxLength(FieldLengths.ExternalId);
        builder.HasOne(x => x.ClientPlan).WithMany().HasForeignKey(x => x.ClientPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ClientPlanId);
        builder.HasIndex(x => x.ExternalPaymentId)
            .IsUnique()
            .HasFilter("[ExternalPaymentId] IS NOT NULL");
    }
}
