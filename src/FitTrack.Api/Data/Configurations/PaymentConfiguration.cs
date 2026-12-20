using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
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
        // Two requests that both try to complete a payment: the second save finds a changed status and fails.
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.HasOne(x => x.ClientPlan).WithMany().HasForeignKey(x => x.ClientPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ClientPlanId);
        // One open or paid payment per purchase; failed and refunded ones stay as history.
        builder.HasIndex(x => x.ClientPlanId, "UX_Payments_ClientPlanId_Open")
            .IsUnique()
            .HasFilter($"[Status] IN ({(int)PaymentStatus.Pending}, {(int)PaymentStatus.Completed})");
        builder.HasIndex(x => x.ExternalPaymentId)
            .IsUnique()
            .HasFilter("[ExternalPaymentId] IS NOT NULL");
    }
}
