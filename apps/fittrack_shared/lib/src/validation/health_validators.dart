/// Input rules of a health log entry, matching the API's `HealthLogLimits` and
/// `HealthLogMessages`.
abstract final class HealthValidators {
  static final _number = RegExp(r'^\d+(\.\d+)?$');

  static const minWeightKg = 20;
  static const maxWeightKg = 500;
  static const weightDecimals = 2;
  static const minCaloriesKcal = 500;
  static const maxCaloriesKcal = 10000;

  static const weightRequiredMessage = 'Unesite težinu u kg.';
  static const weightFormatMessage = 'Unesite težinu kao broj, npr. 80,5.';
  static const weightMessage =
      'Težina mora biti između $minWeightKg i $maxWeightKg kg.';
  static const weightDecimalsMessage =
      'Težina može imati najviše dvije decimale.';
  static const caloriesRequiredMessage = 'Unesite kalorije u kcal.';
  static const caloriesMessage =
      'Kalorije moraju biti između $minCaloriesKcal i $maxCaloriesKcal.';
  static const dateRequiredMessage = 'Odaberite datum.';
  static const dateInFutureMessage = 'Datum ne može biti u budućnosti.';

  /// Reads a weight typed with a comma or a point; null when it is not a number.
  static double? parseWeight(String? value) =>
      double.tryParse((value ?? '').trim().replaceAll(',', '.'));

  static String? weight(String? value) {
    final text = (value ?? '').trim().replaceAll(',', '.');
    if (text.isEmpty) {
      return weightRequiredMessage;
    }
    if (!_number.hasMatch(text)) {
      return weightFormatMessage;
    }
    final weight = double.parse(text);
    if (weight < minWeightKg || weight > maxWeightKg) {
      return weightMessage;
    }
    final dot = text.indexOf('.');
    return dot >= 0 && text.length - dot - 1 > weightDecimals
        ? weightDecimalsMessage
        : null;
  }

  static String? calories(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return caloriesRequiredMessage;
    }
    final calories = int.tryParse(text);
    return calories == null ||
            calories < minCaloriesKcal ||
            calories > maxCaloriesKcal
        ? caloriesMessage
        : null;
  }

  /// [today] is the calendar date of the device. The server accepts up to the
  /// UTC date plus one day, which is never before the device's own today.
  static String? date(DateTime? value, DateTime today) {
    if (value == null) {
      return dateRequiredMessage;
    }
    final day = DateTime(value.year, value.month, value.day);
    final current = DateTime(today.year, today.month, today.day);
    return day.isAfter(current) ? dateInFutureMessage : null;
  }
}
