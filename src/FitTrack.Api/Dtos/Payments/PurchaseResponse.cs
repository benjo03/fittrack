namespace FitTrack.Api.Dtos.Payments;

// Everything the payment sheet needs. ClientSecret is a secret of one PaymentIntent and is never logged.
public sealed record PurchaseResponse(
    int ClientPlanId,
    int PaymentId,
    string ClientSecret,
    string PublishableKey,
    decimal Amount,
    string Currency);
