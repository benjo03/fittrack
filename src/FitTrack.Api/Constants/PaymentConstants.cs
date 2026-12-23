namespace FitTrack.Api.Constants;

public static class PaymentConstants
{
    // An unpaid purchase blocks the plan for this long. After it a new purchase attempt replaces it.
    public static readonly TimeSpan UnpaidPurchaseLifetime = TimeSpan.FromHours(1);

    // Stripe amounts are in the smallest currency unit. Every supported currency (BAM, EUR) has two decimals.
    public const int MinorUnitsPerUnit = 100;

    public const string StripeSignatureHeader = "Stripe-Signature";
    public const string PaymentIntentSucceededEvent = "payment_intent.succeeded";
    public const string ClientPlanMetadataKey = "clientPlanId";
    public const string PaymentMetadataKey = "paymentId";
    public const string RefundKeyPrefix = "fittrack-refund-";

    // Starts the reference of a seeded payment. No money moved for it, so there is nothing to refund at the provider.
    public const string SeedReferencePrefix = "seed_";
    public const string ChargeAlreadyRefundedCode = "charge_already_refunded";
    public const string RefundSucceededStatus = "succeeded";
    public const string IdempotencyKeyPrefix = "fittrack-purchase-";

    public const string SecretKeyPattern = "^sk_test_.+";
    public const string PublishableKeyPattern = "^pk_test_.+";
    public const string CurrencyPattern = "^[a-z]{3}$";
}
