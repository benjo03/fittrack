import 'dart:math';

import '../api/api_exception.dart';

/// One completed set of the last finished workout with an exercise.
class PreviousSet {
  const PreviousSet({
    required this.setType,
    required this.weightKg,
    required this.reps,
    this.isUnilateral = false,
    this.repsLeft,
    this.repsRight,
  });

  factory PreviousSet.fromJson(Map<String, dynamic> json) => switch (json) {
    {'setType': final String setType, 'weightKg': final num weightKg} =>
      PreviousSet(
        setType: setType,
        weightKg: weightKg.toDouble(),
        reps: json['reps'] as int?,
        isUnilateral: json['isUnilateral'] == true,
        repsLeft: json['repsLeft'] as int?,
        repsRight: json['repsRight'] as int?,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String setType;
  final double weightKg;
  final int? reps;
  final bool isUnilateral;
  final int? repsLeft;
  final int? repsRight;

  /// The weight to suggest, or null for a bodyweight set (0 kg).
  double? get weightHint => weightKg > 0 ? weightKg : null;

  /// The reps to suggest for a normal set: the higher side of a unilateral one.
  int? get repsHint => isUnilateral ? _higher(repsLeft, repsRight) : reps;

  /// The reps to suggest for each side of a unilateral set.
  int? get repsLeftHint => isUnilateral ? repsLeft : reps;
  int? get repsRightHint => isUnilateral ? repsRight : reps;

  static int? _higher(int? left, int? right) =>
      left == null || right == null ? left ?? right : max(left, right);
}

/// What was done with an exercise last time, and the weights that are usual
/// for it. The server computes the range; it is null without enough history.
class PreviousPerformance {
  const PreviousPerformance({
    required this.sets,
    this.minUsualWeightKg,
    this.maxUsualWeightKg,
  });

  factory PreviousPerformance.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {'sets': final List<dynamic> sets} => PreviousPerformance(
          sets: sets
              .cast<Map<String, dynamic>>()
              .map(PreviousSet.fromJson)
              .toList(),
          minUsualWeightKg: (json['minUsualWeightKg'] as num?)?.toDouble(),
          maxUsualWeightKg: (json['maxUsualWeightKg'] as num?)?.toDouble(),
        ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final List<PreviousSet> sets;
  final double? minUsualWeightKg;
  final double? maxUsualWeightKg;

  /// The set that matches the set at [position] (from 0) among the sets of
  /// [setType]: the same position, the last one for an extra set, null when
  /// there was no set of that type.
  PreviousSet? setFor(String setType, int position) {
    final ofType = sets.where((set) => set.setType == setType).toList();
    return ofType.isEmpty ? null : ofType[min(position, ofType.length - 1)];
  }

  /// True for a weight far above or below the usual one. 0 kg is bodyweight
  /// and is never questioned.
  bool isUnusualWeight(double weightKg) {
    final lower = minUsualWeightKg;
    final upper = maxUsualWeightKg;
    return weightKg > 0 &&
        lower != null &&
        upper != null &&
        (weightKg < lower || weightKg > upper);
  }
}
