import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'workout.dart';
import 'workout_history.dart';

/// The calls of a logged workout. Every change answers with the whole workout.
class WorkoutService {
  const WorkoutService(this._client);

  static const path = '/workouts';

  final ApiClient _client;

  /// Starts an empty workout, or one from a plan workout.
  Future<Workout> start({int? planWorkoutId, String? name}) async =>
      Workout.fromJson(
        await _client.postObject(path, {
          'planWorkoutId': ?planWorkoutId,
          'name': ?name,
        }),
      );

  /// Finished workouts, newest first. [range] limits them by start time.
  Future<PagedResult<WorkoutHistoryItem>> history({
    required int page,
    required int pageSize,
    WorkoutHistoryRange? range,
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (range?.from != null) 'from': range!.from!.toIso8601String(),
        if (range?.to != null) 'to': range!.to!.toIso8601String(),
      },
    ).query;
    final json = await _client.getObject('$path/history?$query');
    return PagedResult.fromJson(json, WorkoutHistoryItem.fromJson);
  }

  /// A finished workout with all its sets.
  Future<Workout> get(int id) async =>
      Workout.fromJson(await _client.getObject('$path/$id'));

  /// The workout in progress, or null when there is none.
  Future<Workout?> active() async {
    final json = await _client.getOptionalObject('$path/active');
    return json == null ? null : Workout.fromJson(json);
  }

  Future<Workout> addExercise(int id, int exerciseId) async => Workout.fromJson(
    await _client.postObject('$path/$id/exercises', {'exerciseId': exerciseId}),
  );

  Future<Workout> removeExercise(int id, int workoutExerciseId) =>
      _delete('$path/$id/exercises/$workoutExerciseId');

  /// [workoutExerciseIds] are all exercises of the workout in the new order.
  Future<Workout> reorder(int id, List<int> workoutExerciseIds) async =>
      Workout.fromJson(
        await _client.putObject('$path/$id/exercises/order', {
          'exerciseIds': workoutExerciseIds,
        }),
      );

  /// A unilateral set takes [repsLeft] and [repsRight] and no [reps].
  Future<Workout> addSet(
    int id,
    int workoutExerciseId, {
    required String setType,
    required double weightKg,
    required int? reps,
    required int? rir,
    bool isUnilateral = false,
    int? repsLeft,
    int? repsRight,
  }) async => Workout.fromJson(
    await _client.postObject(
      '$path/$id/exercises/$workoutExerciseId/sets',
      _setBody(setType, weightKg, reps, rir, isUnilateral, repsLeft, repsRight),
    ),
  );

  Future<Workout> updateSet(
    int id,
    int workoutExerciseId,
    int setId, {
    required String setType,
    required double weightKg,
    required int? reps,
    required int? rir,
    bool isUnilateral = false,
    int? repsLeft,
    int? repsRight,
  }) async => Workout.fromJson(
    await _client.putObject(
      '$path/$id/exercises/$workoutExerciseId/sets/$setId',
      _setBody(setType, weightKg, reps, rir, isUnilateral, repsLeft, repsRight),
    ),
  );

  Future<Workout> removeSet(int id, int workoutExerciseId, int setId) =>
      _delete('$path/$id/exercises/$workoutExerciseId/sets/$setId');

  Future<Workout> completeSet(int id, int workoutExerciseId, int setId) async =>
      Workout.fromJson(
        await _client.postObject(
          '$path/$id/exercises/$workoutExerciseId/sets/$setId/complete',
          const {},
        ),
      );

  /// Marks a completed set as not completed; its values stay.
  Future<Workout> uncompleteSet(int id, int workoutExerciseId, int setId) =>
      _delete('$path/$id/exercises/$workoutExerciseId/sets/$setId/complete');

  /// Replaces the exercise in place; its logged sets are discarded.
  Future<Workout> swapExercise(
    int id,
    int workoutExerciseId,
    int exerciseId,
  ) async => Workout.fromJson(
    await _client.putObject('$path/$id/exercises/$workoutExerciseId/swap', {
      'exerciseId': exerciseId,
    }),
  );

  /// [endMode] is one of [WorkoutEndModes]; [endedAt] goes with `Custom` only.
  /// With [updateRoutine] the swapped exercises are also written into the
  /// client's own plan.
  Future<Workout> finish(
    int id, {
    bool updateRoutine = false,
    String endMode = WorkoutEndModes.now,
    DateTime? endedAt,
  }) async => Workout.fromJson(
    await _client.postObject('$path/$id/finish', {
      'endMode': endMode,
      'endedAt': ?endedAt?.toUtc().toIso8601String(),
      'updateRoutine': updateRoutine,
    }),
  );

  /// Corrects the end time of a finished workout.
  Future<Workout> updateEndTime(int id, DateTime endedAt) async =>
      Workout.fromJson(
        await _client.putObject('$path/$id/end-time', {
          'endedAt': endedAt.toUtc().toIso8601String(),
        }),
      );

  Future<Workout> discard(int id) async =>
      Workout.fromJson(await _client.postObject('$path/$id/discard', const {}));

  Future<Workout> _delete(String url) async =>
      Workout.fromJson(await _client.deleteObject(url));

  static Map<String, dynamic> _setBody(
    String setType,
    double weightKg,
    int? reps,
    int? rir,
    bool isUnilateral,
    int? repsLeft,
    int? repsRight,
  ) => {
    'setType': setType,
    'weightKg': weightKg,
    'reps': reps,
    'isUnilateral': isUnilateral,
    'repsLeft': repsLeft,
    'repsRight': repsRight,
    'rir': rir,
  };
}
