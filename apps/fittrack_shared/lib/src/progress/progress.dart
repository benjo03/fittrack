import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// The periods of the progress charts in weeks, as the API accepts them.
abstract final class ProgressPeriods {
  static const month = 4;
  static const quarter = 12;
  static const halfYear = 26;

  static const all = [month, quarter, halfYear];

  static String label(int weeks) =>
      weeks == month ? '$weeks sedmice' : '$weeks sedmica';
}

/// The weight of one day.
class WeightPoint {
  const WeightPoint({required this.date, required this.weightKg});

  factory WeightPoint.fromJson(Map<String, dynamic> json) => switch (json) {
    {'date': final String date, 'weightKg': final num weightKg} => WeightPoint(
      date: parseApiDate(date),
      weightKg: weightKg.toDouble(),
    ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// A calendar date without a time.
  final DateTime date;
  final double weightKg;
}

/// The weights of a period, oldest first, with the target of the current goal.
class WeightProgress {
  const WeightProgress({
    required this.points,
    this.targetWeightKg,
    this.targetDate,
  });

  factory WeightProgress.fromJson(Map<String, dynamic> json) => switch (json) {
    {'points': final List<dynamic> points} => WeightProgress(
      points: [
        for (final point in points)
          WeightPoint.fromJson(point as Map<String, dynamic>),
      ],
      targetWeightKg: (json['targetWeightKg'] as num?)?.toDouble(),
      targetDate: switch (json['targetDate']) {
        final String date => parseApiDate(date),
        _ => null,
      },
    ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final List<WeightPoint> points;

  /// Null when the current goal has no target or there is no goal.
  final double? targetWeightKg;
  final DateTime? targetDate;
}

class MuscleGroupVolume {
  const MuscleGroupVolume({
    required this.muscleGroupName,
    required this.volumeKg,
  });

  factory MuscleGroupVolume.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'muscleGroupName': final String muscleGroupName,
          'volumeKg': final num volumeKg,
        } =>
          MuscleGroupVolume(
            muscleGroupName: muscleGroupName,
            volumeKg: volumeKg.toDouble(),
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final String muscleGroupName;
  final double volumeKg;
}

/// The volume of one week, the largest muscle group first.
class WeekVolume {
  const WeekVolume({required this.weekStart, required this.muscleGroups});

  factory WeekVolume.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'weekStart': final String weekStart,
      'muscleGroups': final List<dynamic> muscleGroups,
    } =>
      WeekVolume(
        weekStart: parseApiDate(weekStart),
        muscleGroups: [
          for (final group in muscleGroups)
            MuscleGroupVolume.fromJson(group as Map<String, dynamic>),
        ],
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// The Monday of the week.
  final DateTime weekStart;
  final List<MuscleGroupVolume> muscleGroups;

  /// The Sunday of the week.
  DateTime get weekEnd =>
      DateTime(weekStart.year, weekStart.month, weekStart.day + 6);
}

/// The records of one exercise, each possibly from a different set.
class ExerciseRecord {
  const ExerciseRecord({
    required this.exerciseName,
    required this.muscleGroupName,
    required this.imageUrl,
    required this.maxWeightKg,
    required this.maxReps,
    required this.bestSetVolumeKg,
  });

  factory ExerciseRecord.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'exerciseName': final String exerciseName,
      'muscleGroupName': final String muscleGroupName,
      'maxWeightKg': final num maxWeightKg,
      'maxReps': final int maxReps,
      'bestSetVolumeKg': final num bestSetVolumeKg,
    } =>
      ExerciseRecord(
        exerciseName: exerciseName,
        muscleGroupName: muscleGroupName,
        imageUrl: json['imageUrl'] as String?,
        maxWeightKg: maxWeightKg.toDouble(),
        maxReps: maxReps,
        bestSetVolumeKg: bestSetVolumeKg.toDouble(),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String exerciseName;
  final String muscleGroupName;
  final String? imageUrl;
  final double maxWeightKg;
  final int maxReps;
  final double bestSetVolumeKg;
}
