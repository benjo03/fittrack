import '../validation/plan_validators.dart';

/// The one place that decides how a price is written. The API charges in BAM
/// (`PAYMENT_CURRENCY` in `.env`); the app shows it as KM.
abstract final class PriceFormat {
  static const currencyLabel = 'KM';

  /// `29,90 KM`, the form every screen shows a price in.
  static String format(double value) =>
      '${PlanValidators.formatPrice(value)} $currencyLabel';
}
