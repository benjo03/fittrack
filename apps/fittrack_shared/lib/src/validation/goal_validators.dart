import 'health_validators.dart';

/// Input rules of the target of a goal, matching the API's `GoalLimits` and
/// `GoalMessages`. The weight limits are the ones of a health log entry.
abstract final class GoalValidators {
  static final _number = RegExp(r'^\d+(\.\d+)?$');

  static const minDaysAhead = 7;
  static const maxYearsAhead = 2;

  static const weightFormatMessage =
      'Unesite ciljnu težinu kao broj, npr. 75,5.';
  static const weightMessage =
      'Ciljna težina mora biti između ${HealthValidators.minWeightKg} i ${HealthValidators.maxWeightKg} kg.';
  static const weightDecimalsMessage =
      'Ciljna težina može imati najviše dvije decimale.';
  static const weightRequiredMessage = 'Unesite ciljnu težinu uz ciljni datum.';
  static const dateRequiredMessage = 'Odaberite ciljni datum uz ciljnu težinu.';
  static const dateTooSoonMessage =
      'Ciljni datum mora biti najmanje $minDaysAhead dana unaprijed.';
  static const dateTooFarMessage =
      'Ciljni datum može biti najviše $maxYearsAhead godine unaprijed.';
  static const belowLatestTemplate =
      'Ciljna težina mora biti manja od posljednje unesene težine ({0} kg).';
  static const aboveLatestTemplate =
      'Ciljna težina mora biti veća od posljednje unesene težine ({0} kg).';

  /// Optional: empty is valid unless a [dateChosen] needs its weight. A lose
  /// goal needs a weight below [latestWeightKg], a gain goal above it; nothing
  /// is compared while no weight is logged.
  static String? targetWeight(
    String? value, {
    required bool dateChosen,
    required String goalType,
    double? latestWeightKg,
  }) {
    final text = (value ?? '').trim().replaceAll(',', '.');
    if (text.isEmpty) {
      return dateChosen ? weightRequiredMessage : null;
    }
    if (!_number.hasMatch(text)) {
      return weightFormatMessage;
    }
    final weight = double.parse(text);
    if (weight < HealthValidators.minWeightKg ||
        weight > HealthValidators.maxWeightKg) {
      return weightMessage;
    }
    final dot = text.indexOf('.');
    if (dot >= 0 && text.length - dot - 1 > HealthValidators.weightDecimals) {
      return weightDecimalsMessage;
    }
    if (latestWeightKg == null) {
      return null;
    }
    final shown = _shown(latestWeightKg);
    if (goalType == 'Lose' && weight >= latestWeightKg) {
      return belowLatestTemplate.replaceFirst('{0}', shown);
    }
    if (goalType == 'Gain' && weight <= latestWeightKg) {
      return aboveLatestTemplate.replaceFirst('{0}', shown);
    }
    return null;
  }

  /// Optional: null is valid unless a [weightEntered] needs its date. [today]
  /// is the calendar date of the device.
  static String? targetDate(
    DateTime? value,
    DateTime today, {
    required bool weightEntered,
  }) {
    if (value == null) {
      return weightEntered ? dateRequiredMessage : null;
    }
    final day = DateTime(value.year, value.month, value.day);
    if (day.isBefore(earliest(today))) {
      return dateTooSoonMessage;
    }
    return day.isAfter(latest(today)) ? dateTooFarMessage : null;
  }

  static DateTime earliest(DateTime today) =>
      DateTime(today.year, today.month, today.day + minDaysAhead);

  static DateTime latest(DateTime today) =>
      DateTime(today.year + maxYearsAhead, today.month, today.day);

  /// A weight with a decimal comma and no trailing zeros, as the API writes it.
  static String _shown(double weight) {
    final text = weight.toStringAsFixed(2).replaceFirst(RegExp(r'\.?0+$'), '');
    return text.replaceAll('.', ',');
  }
}
