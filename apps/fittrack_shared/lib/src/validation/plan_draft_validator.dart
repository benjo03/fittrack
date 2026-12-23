import '../plans/plan.dart';
import '../plans/plan_limits.dart';
import 'plan_validators.dart';

/// Checks a whole plan draft at once, also the parts of it that are not on
/// screen, so the editor can tell which tab an error belongs to.
///
/// The keys are the field names the API uses in its validation errors, for
/// example `workouts[0].exercises[1].sets[2].targetReps`, in screen order.
abstract final class PlanDraftValidator {
  static Map<String, String> validate(PlanDraft draft) {
    final errors = <String, String>{};
    void check(String path, String? message) {
      if (message != null) {
        errors[path] = message;
      }
    }

    if (!draft.isContentOnly) {
      check('name', PlanValidators.name(draft.name));
      check('description', PlanValidators.description(draft.description));
      check('splitTypeId', PlanValidators.splitType(draft.splitTypeId));
      if (!draft.isPersonal) {
        check(
          'durationWeeks',
          PlanValidators.weeks(draft.durationWeeks?.toString()),
        );
        check('price', PlanValidators.priceAmount(draft.price));
      }
    }
    if (draft.workouts.isEmpty ||
        draft.workouts.length > PlanLimits.maxWorkouts) {
      check('workouts', PlanValidators.workoutsMessage);
    }

    for (var w = 0; w < draft.workouts.length; w++) {
      final workout = draft.workouts[w];
      final workoutPath = 'workouts[$w]';
      check('$workoutPath.name', PlanValidators.workoutName(workout.name));
      if (workout.exercises.isEmpty ||
          workout.exercises.length > PlanLimits.maxExercisesPerWorkout) {
        check('$workoutPath.exercises', PlanValidators.exercisesMessage);
      }

      for (var e = 0; e < workout.exercises.length; e++) {
        final exercise = workout.exercises[e];
        final exercisePath = '$workoutPath.exercises[$e]';
        if (exercise.sets.isEmpty ||
            exercise.sets.length > PlanLimits.maxSetsPerExercise) {
          check('$exercisePath.sets', PlanValidators.setsMessage);
        }

        for (var s = 0; s < exercise.sets.length; s++) {
          final set = exercise.sets[s];
          final setPath = '$exercisePath.sets[$s]';
          check(
            '$setPath.targetReps',
            PlanValidators.reps(set.targetReps?.toString()),
          );
          check(
            '$setPath.targetRepsMax',
            PlanValidators.repsMaxValue(set.targetRepsMax, set.targetReps),
          );
          check(
            '$setPath.targetRir',
            PlanValidators.rir(set.targetRir?.toString()),
          );
        }
      }
    }
    return errors;
  }

  /// Whether an error path belongs to the "Treninzi" tab; the rest is "Osnovno".
  static bool isWorkoutPath(String path) => path.startsWith('workouts');

  static final _location = RegExp(
    r'^workouts\[(\d+)\](?:\.exercises\[(\d+)\](?:\.sets\[(\d+)\])?)?',
  );

  /// Where an error is, in words: `Trening 1, vježba 2, serija 3`. Empty for
  /// the fields of the basic tab.
  static String describeLocation(String path) {
    final match = _location.firstMatch(path);
    if (match == null) {
      return '';
    }
    final parts = [
      'Trening ${int.parse(match[1]!) + 1}',
      if (match[2] != null) 'vježba ${int.parse(match[2]!) + 1}',
      if (match[3] != null) 'serija ${int.parse(match[3]!) + 1}',
    ];
    return parts.join(', ');
  }
}
