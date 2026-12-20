/// What the payment sheet needs to charge one purchase. [clientSecret] belongs
/// to one payment and is never stored or logged.
class PurchaseSession {
  const PurchaseSession({
    required this.paymentId,
    required this.clientSecret,
    required this.publishableKey,
    required this.amount,
    required this.currency,
  });

  factory PurchaseSession.fromJson(Map<String, dynamic> json) =>
      PurchaseSession(
        paymentId: json['paymentId'] as int,
        clientSecret: json['clientSecret'] as String,
        publishableKey: json['publishableKey'] as String,
        amount: (json['amount'] as num).toDouble(),
        currency: json['currency'] as String,
      );

  /// Used only in calls to the API, never shown.
  final int paymentId;
  final String clientSecret;
  final String publishableKey;
  final double amount;
  final String currency;
}

/// The answer of the server to "is this payment completed?".
class PaymentStatusResult {
  const PaymentStatusResult({required this.isPaid, required this.status});

  factory PaymentStatusResult.fromJson(Map<String, dynamic> json) =>
      PaymentStatusResult(
        isPaid: json['isPaid'] as bool,
        status: json['status'] as String,
      );

  final bool isPaid;
  final String status;
}
