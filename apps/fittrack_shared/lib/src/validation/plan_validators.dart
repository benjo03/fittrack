import '../plans/plan_limits.dart';

/// Input rules for a plan. Limits and messages are the API's `PlanLimits` and
/// `PlanMessages`; a test compares them with the C# source.
abstract final class PlanValidators {
  static const nameMessage = 'Naziv plana mora imati 2 do 100 znakova.';
  static const descriptionMessage = 'Opis može imati najviše 2000 znakova.';
  static const splitTypeMessage = 'Odaberite vrstu splita.';
  static const weeksMessage = 'Trajanje mora biti od 1 do 52 sedmice.';
  static const priceMessage = 'Cijena mora biti između 2,00 i 9999,99.';
  static const workoutsMessage = 'Plan mora imati od 1 do 7 treninga.';
  static const workoutNameMessage =
      'Naziv treninga mora imati 2 do 100 znakova.';
  static const exercisesMessage = 'Trening mora imati od 1 do 15 vježbi.';
  static const exerciseMessage = 'Odaberite vježbu.';
  static const setsMessage = 'Vježba mora imati od 1 do 10 serija.';
  static const repsMessage = 'Broj ponavljanja mora biti od 1 do 100.';
  static const rirMessage = 'RIR mora biti od 0 do 10.';
  static const repsMaxMessage =
      'Gornja granica ponavljanja mora biti od 1 do 100.';
  static const repsRangeMessage =
      'Gornja granica ne smije biti manja od donje.';

  static const weeksRangeMessage =
      'Najmanji broj sedmica ne smije biti veći od najvećeg.';
  static const priceRangeMessage =
      'Najmanja cijena ne smije biti veća od najveće.';

  /// Not an API message: a filter price may be 0, a plan price may not.
  static const filterPriceMessage = 'Cijena mora biti između 0,00 i 9999,99.';

  /// Not an API message: the server would round more decimals silently.
  static const priceDecimalsMessage =
      'Cijena može imati najviše ${PlanLimits.priceDecimals} decimale.';

  static final _wholeNumber = RegExp(r'^[0-9]+$');
  static final _price = RegExp(r'^[0-9]+(?:[.,][0-9]+)?$');

  static String? name(String? value) =>
      _lengthOk(value, PlanLimits.nameMinLength, PlanLimits.nameMaxLength)
      ? null
      : nameMessage;

  static String? workoutName(String? value) =>
      _lengthOk(value, PlanLimits.nameMinLength, PlanLimits.nameMaxLength)
      ? null
      : workoutNameMessage;

  /// The description may be left out.
  static String? description(String? value) =>
      (value?.trim().length ?? 0) > PlanLimits.descriptionMaxLength
      ? descriptionMessage
      : null;

  static String? splitType(int? value) =>
      value == null ? splitTypeMessage : null;

  static String? weeks(String? value) =>
      _inRange(value, PlanLimits.minWeeks, PlanLimits.maxWeeks, weeksMessage);

  static String? reps(String? value) =>
      _inRange(value, PlanLimits.minReps, PlanLimits.maxReps, repsMessage);

  /// RIR may be left out.
  static String? rir(String? value) => (value?.trim().isEmpty ?? true)
      ? null
      : _inRange(value, PlanLimits.minRir, PlanLimits.maxRir, rirMessage);

  static String? price(String? value) {
    final text = value?.trim() ?? '';
    if (!_price.hasMatch(text)) {
      return priceMessage;
    }
    final decimals = text.split(RegExp(r'[.,]'));
    if (decimals.length > 1 && decimals[1].length > PlanLimits.priceDecimals) {
      return priceDecimalsMessage;
    }
    final amount = parsePrice(text);
    return amount == null ||
            amount < PlanLimits.minPrice ||
            amount > PlanLimits.maxPrice
        ? priceMessage
        : null;
  }

  /// A catalog filter field: may be left empty.
  static String? optionalWeeks(String? value) =>
      (value?.trim().isEmpty ?? true) ? null : weeks(value);

  /// A catalog filter price: may be left empty, from 0 up to the plan maximum.
  static String? optionalPrice(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return null;
    }
    if (!_price.hasMatch(text)) {
      return filterPriceMessage;
    }
    final decimals = text.split(RegExp(r'[.,]'));
    if (decimals.length > 1 && decimals[1].length > PlanLimits.priceDecimals) {
      return priceDecimalsMessage;
    }
    final amount = parsePrice(text);
    return amount == null || amount > PlanLimits.maxPrice
        ? filterPriceMessage
        : null;
  }

  /// "From" above "to" of two whole numbers that were already checked.
  static String? weeksOrder(String? from, String? to) {
    final min = int.tryParse(from?.trim() ?? '');
    final max = int.tryParse(to?.trim() ?? '');
    return min != null && max != null && min > max ? weeksRangeMessage : null;
  }

  /// "From" above "to" of two prices that were already checked.
  static String? priceOrder(String? from, String? to) {
    final min = parsePrice(from);
    final max = parsePrice(to);
    return min != null && max != null && min > max ? priceRangeMessage : null;
  }

  /// The upper rep limit may be left out; it must not be below the lower one.
  static String? repsMaxValue(int? max, int? reps) {
    if (max == null) {
      return null;
    }
    if (max < PlanLimits.minReps || max > PlanLimits.maxReps) {
      return repsMaxMessage;
    }
    return reps != null && max < reps ? repsRangeMessage : null;
  }

  /// A price that was already read from the field.
  static String? priceAmount(double? amount) {
    if (amount == null ||
        amount < PlanLimits.minPrice ||
        amount > PlanLimits.maxPrice) {
      return priceMessage;
    }
    final cents = amount * 100;
    return (cents - cents.roundToDouble()).abs() > 1e-6
        ? priceDecimalsMessage
        : null;
  }

  /// Reads `9,99` and `9.99`; null when the text is not a number.
  static double? parsePrice(String? value) =>
      double.tryParse((value ?? '').trim().replaceAll(',', '.'));

  /// A price as it is typed back into the field, with a decimal comma.
  static String formatPrice(double value) =>
      value.toStringAsFixed(PlanLimits.priceDecimals).replaceAll('.', ',');

  static bool _lengthOk(String? value, int min, int max) {
    final length = value?.trim().length ?? 0;
    return length >= min && length <= max;
  }

  static String? _inRange(String? value, int min, int max, String message) {
    final text = value?.trim() ?? '';
    if (!_wholeNumber.hasMatch(text)) {
      return message;
    }
    final number = int.tryParse(text);
    return number == null || number < min || number > max ? message : null;
  }
}
