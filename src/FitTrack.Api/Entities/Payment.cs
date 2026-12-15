using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class Payment
{
    public int Id { get; set; }
    public int ClientPlanId { get; set; }
    public ClientPlan ClientPlan { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; }
    public PaymentProvider Provider { get; set; }
    public string? ExternalPaymentId { get; set; }
    public string? ExternalRefundId { get; set; }
    public decimal RefundedAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}
