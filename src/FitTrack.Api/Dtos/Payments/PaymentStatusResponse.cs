using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Payments;

public sealed record PaymentStatusResponse(int PaymentId, int ClientPlanId, PaymentStatus Status, bool IsPaid);
