/// The whole minutes after the start that the end of a workout can be set to:
/// from the last completed set until now, at most [maxSpan] past that set.
class WorkoutEndRange {
  factory WorkoutEndRange({
    required DateTime startedAt,
    required DateTime? lastSetCompletedAt,
    required DateTime now,
  }) {
    final untilLastSet = lastSetCompletedAt == null
        ? 0
        : (lastSetCompletedAt.difference(startedAt).inMicroseconds /
                  Duration.microsecondsPerMinute)
              .ceil();
    // The end must be after the start.
    final min = untilLastSet < 1 ? 1 : untilLastSet;
    final untilNow = now.difference(startedAt).inMinutes;
    final limit = min + maxSpan.inMinutes;
    final latest = untilNow < limit ? untilNow : limit;
    return WorkoutEndRange._(startedAt, min, latest < min ? min : latest);
  }

  const WorkoutEndRange._(this.startedAt, this.min, this.max);

  static const maxSpan = Duration(hours: 6);

  final DateTime startedAt;
  final int min;
  final int max;

  /// Only one duration can be chosen.
  bool get isFixed => min == max;

  int clamp(int minutes) => minutes.clamp(min, max);

  DateTime endAfter(int minutes) => startedAt.add(Duration(minutes: minutes));
}
