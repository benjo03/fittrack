import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// One day of the health log.
class HealthLogEntry {
  const HealthLogEntry({
    required this.id,
    required this.date,
    required this.weightKg,
    required this.caloriesKcal,
  });

  factory HealthLogEntry.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'date': final String date,
      'weightKg': final num weightKg,
      'caloriesKcal': final int caloriesKcal,
    } =>
      HealthLogEntry(
        id: id,
        date: parseApiDate(date),
        weightKg: weightKg.toDouble(),
        caloriesKcal: caloriesKcal,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// Used only in calls to the API, never shown.
  final int id;

  /// A calendar date without a time.
  final DateTime date;
  final double weightKg;
  final int caloriesKcal;
}

/// What the goal of the user is, equal to the API's `GoalType`.
abstract final class GoalTypes {
  static const lose = 'Lose';
  static const maintain = 'Maintain';
  static const gain = 'Gain';

  static const all = [lose, maintain, gain];

  static String label(String goal) => switch (goal) {
    lose => 'Smanjenje težine',
    maintain => 'Održavanje težine',
    gain => 'Povećanje težine',
    _ => goal,
  };
}

class Goal {
  const Goal({
    required this.goalType,
    required this.isCurrent,
    required this.createdAt,
    this.targetWeightKg,
    this.targetDate,
  });

  factory Goal.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'goalType': final String goalType,
      'isCurrent': final bool isCurrent,
      'createdAt': final String createdAt,
    } =>
      Goal(
        goalType: goalType,
        isCurrent: isCurrent,
        createdAt: parseServerTime(createdAt),
        targetWeightKg: (json['targetWeightKg'] as num?)?.toDouble(),
        targetDate: switch (json['targetDate']) {
          final String date => parseApiDate(date),
          _ => null,
        },
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// One of `GoalTypes.all`.
  final String goalType;
  final bool isCurrent;
  final DateTime createdAt;

  /// Both are set or both are null; a maintain goal has neither.
  final double? targetWeightKg;

  /// A calendar date without a time.
  final DateTime? targetDate;
}
