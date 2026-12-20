import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_stripe/flutter_stripe.dart' as stripe;
import 'package:material_ui/material_ui.dart' show ThemeMode;

/// How the payment sheet ended. A failure is thrown as [PaymentSheetFailure].
enum PaymentSheetOutcome { completed, cancelled }

/// A payment the card was refused for, or another problem of the sheet, with a
/// message that can be shown to the user.
class PaymentSheetFailure implements Exception {
  const PaymentSheetFailure(this.message);

  final String message;
}

/// Shows the payment sheet for one purchase. The plan details page takes it as
/// a parameter, so tests can replace the Stripe plugin.
typedef PaymentSheetPresenter = Future<PaymentSheetOutcome> Function(
  PurchaseSession session,
);

const _merchantName = 'FitTrack';
const _failureMessage =
    'Plaćanje nije uspjelo. Provjerite karticu i pokušajte ponovo.';

Future<PaymentSheetOutcome> presentStripePaymentSheet(
  PurchaseSession session,
) async {
  stripe.Stripe.publishableKey = session.publishableKey;
  await stripe.Stripe.instance.applySettings();

  try {
    await stripe.Stripe.instance.initPaymentSheet(
      paymentSheetParameters: stripe.SetupPaymentSheetParameters(
        paymentIntentClientSecret: session.clientSecret,
        merchantDisplayName: _merchantName,
        style: ThemeMode.dark,
      ),
    );
    await stripe.Stripe.instance.presentPaymentSheet();
    return PaymentSheetOutcome.completed;
  } on stripe.StripeException catch (error) {
    if (error.error.code == stripe.FailureCode.Canceled) {
      return PaymentSheetOutcome.cancelled;
    }
    throw const PaymentSheetFailure(_failureMessage);
  }
}
