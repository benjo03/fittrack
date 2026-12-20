import '../validation/plan_validators.dart';

/// The one place that decides how a price is written. Step 3.4 decides whether
/// the label stays KM (BAM) or becomes EUR.
abstract final class PriceFormat {
  static const currencyLabel = 'KM';

  /// `29,90 KM`, the form every screen shows a price in.
  static String format(double value) =>
      '${PlanValidators.formatPrice(value)} $currencyLabel';
}
