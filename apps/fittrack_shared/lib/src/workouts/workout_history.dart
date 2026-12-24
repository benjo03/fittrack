import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// One finished workout in the history list.
class WorkoutHistoryItem {
  const WorkoutHistoryItem({
    required this.id,
    required this.name,
    required this.startedAt,
    required this.endedAt,
    required this.exerciseCount,
    required this.completedSetCount,
    required this.volumeKg,
  });

  factory WorkoutHistoryItem.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'id': final int id,
          'name': final String name,
          'startedAt': final String startedAt,
          'endedAt': final String endedAt,
          'exerciseCount': final int exerciseCount,
          'completedSetCount': final int completedSetCount,
          'volumeKg': final num volumeKg,
        } =>
          WorkoutHistoryItem(
            id: id,
            name: name,
            startedAt: parseServerTime(startedAt),
            endedAt: parseServerTime(endedAt),
            exerciseCount: exerciseCount,
            completedSetCount: completedSetCount,
            volumeKg: volumeKg.toDouble(),
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
  final DateTime startedAt;
  final DateTime endedAt;
  final int exerciseCount;
  final int completedSetCount;
  final double volumeKg;

  Duration get duration {
    final value = endedAt.difference(startedAt);
    return value.isNegative ? Duration.zero : value;
  }
}

/// The two ends the history call takes for a range of chosen local days.
class WorkoutHistoryRange {
  const WorkoutHistoryRange({required this.from, required this.to});

  /// [firstDay] and [lastDay] are calendar dates of the device; either may be
  /// null. The start is the beginning of the first day. The end is the
  /// beginning of the day after the last day (exclusive), so the last day is
  /// included whole, also on a day with a clock change. Both go out as UTC.
  factory WorkoutHistoryRange.ofDays(DateTime? firstDay, DateTime? lastDay) =>
      WorkoutHistoryRange(
        from: firstDay == null
            ? null
            : DateTime(firstDay.year, firstDay.month, firstDay.day).toUtc(),
        to: lastDay == null
            ? null
            : DateTime(lastDay.year, lastDay.month, lastDay.day + 1).toUtc(),
      );

  final DateTime? from;
  final DateTime? to;

  static const invalidMessage = 'Datum "Do" ne može biti prije datuma "Od".';

  /// The message under the "Do" field, or null when the days are in order.
  static String? validate(DateTime? firstDay, DateTime? lastDay) {
    if (firstDay == null || lastDay == null) {
      return null;
    }
    final first = DateTime(firstDay.year, firstDay.month, firstDay.day);
    final last = DateTime(lastDay.year, lastDay.month, lastDay.day);
    return last.isBefore(first) ? invalidMessage : null;
  }
}

/// Texts of a workout in the history: volume and duration.
abstract final class WorkoutFormat {
  /// `1.150 kg`: whole kilograms, a dot between thousands.
  static String volume(double kilograms) {
    final digits = kilograms.round().toString();
    final grouped = StringBuffer();
    for (var i = 0; i < digits.length; i++) {
      if (i > 0 && (digits.length - i) % 3 == 0) {
        grouped.write('.');
      }
      grouped.write(digits[i]);
    }
    return '$grouped kg';
  }

  /// `45 min`, or `1 h 05 min` from an hour on.
  static String duration(Duration value) {
    final minutes = value.inMinutes;
    if (minutes < 60) {
      return '$minutes min';
    }
    return '${minutes ~/ 60} h ${(minutes % 60).toString().padLeft(2, '0')} min';
  }

  /// `Trajanje: 45 min` from [start] to [end], never below zero.
  static String durationLabel(DateTime start, DateTime end) {
    final value = end.difference(start);
    return 'Trajanje: ${duration(value.isNegative ? Duration.zero : value)}';
  }

  /// The duration and the end: `Trajanje: 1 h 20 min · Kraj: 18:05`, with the
  /// date of the end when it falls on another day than the start.
  static String endLabel(DateTime start, DateTime end) =>
      '${durationLabel(start, end)} · Kraj: '
      '${isSameLocalDay(start, end) ? formatTime(end) : formatDateTime(end)}';

  /// The reps of a logged set: `8`, or `L 8 / D 7` for a unilateral one.
  /// Null when a normal set has none yet.
  static String? reps({
    required int? reps,
    required bool isUnilateral,
    required int? left,
    required int? right,
  }) => isUnilateral ? 'L $left / D $right' : reps?.toString();

  /// A weight as typed: `60`, `62,5`.
  static String weight(double kilograms) {
    final text = kilograms == kilograms.roundToDouble()
        ? kilograms.toStringAsFixed(0)
        : kilograms.toString().replaceAll('.', ',');
    return text;
  }
}
