import '../api/api_exception.dart';
import '../formatting/date_format.dart';
import 'previous_performance.dart';

/// The statuses of a logged workout, equal to the API's `WorkoutLogStatus`.
abstract final class WorkoutStatuses {
  static const inProgress = 'InProgress';
  static const completed = 'Completed';
  static const discarded = 'Discarded';
}

/// Where the end time of a finished workout comes from, equal to the API's
/// `WorkoutEndMode`.
abstract final class WorkoutEndModes {
  static const now = 'Now';
  static const custom = 'Custom';
  static const lastSet = 'LastSet';
}

/// The kinds of personal record a set can hold, equal to the API's
/// `RecordType`, with the words the client reads.
abstract final class RecordTypes {
  static const weight = 'Weight';
  static const reps = 'Reps';
  static const volume = 'Volume';
  static const all = [weight, reps, volume];

  static const _names = {
    weight: 'najveća težina',
    reps: 'najviše ponavljanja',
    volume: 'najbolji volumen',
  };
  static const _titles = {
    weight: 'Najveća težina',
    reps: 'Najviše ponavljanja',
    volume: 'Najbolji volumen',
  };

  /// The heading of one record, for example "Najveća težina".
  static String title(String type) => _titles[type]!;

  /// What a set says about its records.
  static String label(List<String> records) =>
      'Novi rekord: ${[for (final type in records) _names[type]!].join(', ')}';
}

/// The best set of one exercise for one kind of record in one workout.
typedef WorkoutRecord = ({
  WorkoutExercise exercise,
  String type,
  WorkoutSet set,
});

/// A set target of the plan for one exercise. The range is `targetReps` to
/// `targetRepsMax` when the maximum is set.
class PlanTarget {
  const PlanTarget({
    required this.order,
    required this.setType,
    required this.targetReps,
    required this.targetRepsMax,
    required this.targetRir,
    required this.isUnilateral,
  });

  factory PlanTarget.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'order': final int order,
      'setType': final String setType,
      'targetReps': final int targetReps,
      'isUnilateral': final bool isUnilateral,
    } =>
      PlanTarget(
        order: order,
        setType: setType,
        targetReps: targetReps,
        targetRepsMax: json['targetRepsMax'] as int?,
        targetRir: json['targetRir'] as int?,
        isUnilateral: isUnilateral,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final int order;
  final String setType;
  final int targetReps;
  final int? targetRepsMax;
  final int? targetRir;
  final bool isUnilateral;
}

/// One set of a logged exercise. It counts as done when [completedAt] is set.
class WorkoutSet {
  const WorkoutSet({
    required this.id,
    required this.order,
    required this.setType,
    required this.weightKg,
    required this.reps,
    required this.rir,
    required this.completedAt,
    this.isUnilateral = false,
    this.repsLeft,
    this.repsRight,
    this.records = const [],
  });

  factory WorkoutSet.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'order': final int order,
      'setType': final String setType,
      'weightKg': final num weightKg,
    } =>
      WorkoutSet(
        id: id,
        order: order,
        setType: setType,
        weightKg: weightKg.toDouble(),
        reps: json['reps'] as int?,
        isUnilateral: json['isUnilateral'] == true,
        repsLeft: json['repsLeft'] as int?,
        repsRight: json['repsRight'] as int?,
        rir: json['rir'] as int?,
        completedAt: json['completedAt'] is String
            ? parseServerTime(json['completedAt'] as String)
            : null,
        records: (json['records'] as List<dynamic>? ?? const [])
            .cast<String>()
            .where(RecordTypes.all.contains)
            .toList(),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// Used only in calls to the API, never shown.
  final int id;
  final int order;
  final String setType;
  final double weightKg;

  /// Null on a unilateral set, which has [repsLeft] and [repsRight] instead.
  final int? reps;
  final bool isUnilateral;
  final int? repsLeft;
  final int? repsRight;
  final int? rir;
  final DateTime? completedAt;

  /// The personal records this set holds, as [RecordTypes].
  final List<String> records;

  bool get isCompleted => completedAt != null;
  bool get isWarmUp => setType == 'WarmUp';
}

/// An exercise of a logged workout with its sets and the plan's targets.
class WorkoutExercise {
  const WorkoutExercise({
    required this.id,
    required this.exerciseId,
    required this.exerciseName,
    required this.muscleGroupName,
    required this.imageUrl,
    required this.order,
    required this.sets,
    required this.targets,
    this.previous,
  });

  factory WorkoutExercise.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'exerciseId': final int exerciseId,
      'exerciseName': final String exerciseName,
      'muscleGroupName': final String muscleGroupName,
      'order': final int order,
      'sets': final List<dynamic> sets,
      'targets': final List<dynamic> targets,
    } =>
      WorkoutExercise(
        id: id,
        exerciseId: exerciseId,
        exerciseName: exerciseName,
        muscleGroupName: muscleGroupName,
        imageUrl: json['imageUrl'] as String?,
        order: order,
        sets: sets
            .cast<Map<String, dynamic>>()
            .map(WorkoutSet.fromJson)
            .toList(),
        targets: targets
            .cast<Map<String, dynamic>>()
            .map(PlanTarget.fromJson)
            .toList(),
        previous: json['previous'] is Map<String, dynamic>
            ? PreviousPerformance.fromJson(
                json['previous'] as Map<String, dynamic>,
              )
            : null,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// The id of this exercise inside the workout, used only in calls.
  final int id;
  final int exerciseId;
  final String exerciseName;
  final String muscleGroupName;
  final String? imageUrl;
  final int order;
  final List<WorkoutSet> sets;
  final List<PlanTarget> targets;

  /// Null when the exercise was never done before, and on a finished workout.
  final PreviousPerformance? previous;

  /// The target of the set at [index], or null when the plan has none for it.
  PlanTarget? targetFor(int index) =>
      index < targets.length ? targets[index] : null;
}

/// A swap the routine of an own plan can take over at the finish: the exercise
/// the plan has now and the one the workout used instead.
class RoutineUpdateOption {
  const RoutineUpdateOption({
    required this.planExerciseName,
    required this.workoutExerciseName,
  });

  factory RoutineUpdateOption.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'planExerciseName': final String planExerciseName,
          'workoutExerciseName': final String workoutExerciseName,
        } =>
          RoutineUpdateOption(
            planExerciseName: planExerciseName,
            workoutExerciseName: workoutExerciseName,
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final String planExerciseName;
  final String workoutExerciseName;
}

/// A logged workout as the API returns it.
class Workout {
  const Workout({
    required this.id,
    required this.name,
    required this.status,
    required this.startedAt,
    required this.endedAt,
    required this.volumeKg,
    required this.exercises,
    this.routineUpdateOptions = const [],
    this.isForgotten = false,
  });

  factory Workout.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'name': final String name,
      'status': final String status,
      'startedAt': final String startedAt,
      'exercises': final List<dynamic> exercises,
    } =>
      Workout(
        id: id,
        name: name,
        status: status,
        startedAt: parseServerTime(startedAt),
        endedAt: json['endedAt'] is String
            ? parseServerTime(json['endedAt'] as String)
            : null,
        volumeKg: (json['volumeKg'] as num?)?.toDouble() ?? 0,
        exercises: exercises
            .cast<Map<String, dynamic>>()
            .map(WorkoutExercise.fromJson)
            .toList(),
        routineUpdateOptions:
            (json['routineUpdateOptions'] as List<dynamic>? ?? const [])
                .cast<Map<String, dynamic>>()
                .map(RoutineUpdateOption.fromJson)
                .toList(),
        isForgotten: json['isForgotten'] == true,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
  final String status;
  final DateTime startedAt;
  final DateTime? endedAt;

  /// Completed sets without warm-ups, weight times reps (both sides of a
  /// unilateral set), as the server counts it.
  final double volumeKg;
  final List<WorkoutExercise> exercises;

  /// The net swaps of a workout from an own plan; empty for any other workout.
  final List<RoutineUpdateOption> routineUpdateOptions;

  /// In progress and idle for longer than the server's limit, as of the read.
  final bool isForgotten;

  /// The latest completion among all sets, or null when no set is completed.
  DateTime? get lastSetCompletedAt => exercises
      .expand((exercise) => exercise.sets)
      .map((set) => set.completedAt)
      .nonNulls
      .fold<DateTime?>(
        null,
        (latest, value) =>
            latest == null || value.isAfter(latest) ? value : latest,
      );

  /// One entry per exercise and kind of record: the set that holds it last,
  /// which is the best one, because every record beats the ones before it. An
  /// exercise that is twice in the workout counts once.
  List<WorkoutRecord> get finalRecords => [
    for (final exercise in {
      for (final entry in exercises.reversed) entry.exerciseId: entry,
    }.values.toList().reversed)
      for (final type in RecordTypes.all)
        if (_latestHolder(exercise.exerciseId, type) case final set?)
          (exercise: exercise, type: type, set: set),
  ];

  WorkoutSet? _latestHolder(int exerciseId, String type) => exercises
      .where((entry) => entry.exerciseId == exerciseId)
      .expand((entry) => entry.sets)
      .where((set) => set.isCompleted && set.records.contains(type))
      .fold<WorkoutSet?>(
        null,
        (latest, set) =>
            latest == null || !set.completedAt!.isBefore(latest.completedAt!)
            ? set
            : latest,
      );

  int get completedSetCount => exercises.fold(
    0,
    (sum, exercise) =>
        sum + exercise.sets.where((value) => value.isCompleted).length,
  );
}
