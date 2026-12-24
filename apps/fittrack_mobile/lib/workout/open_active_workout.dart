import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/active_workout_page.dart';
import '../screens/workout_finish_page.dart';
import 'active_workout_controller.dart';

/// Reads the workout in progress again and opens it.
Future<void> resumeActiveWorkout(
  BuildContext context, {
  required ActiveWorkoutController controller,
  required ExerciseService exercises,
  required ReferenceDataService muscleGroups,
  required ReferenceDataService equipmentTypes,
}) async {
  final messenger = ScaffoldMessenger.of(context);
  final Workout? active;
  try {
    active = await controller.readForOpening();
  } on ApiException catch (error) {
    messenger
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(error.message)));
    return;
  }
  if (active == null || !context.mounted) {
    return;
  }
  await showActiveWorkout(
    context,
    active,
    controller: controller,
    exercises: exercises,
    muscleGroups: muscleGroups,
    equipmentTypes: equipmentTypes,
  );
}

/// Shows the workout page; after a finish or a discard the server is read
/// again and the message is shown on the screen below, or on the finish screen
/// when the workout set a record. The caller may be gone by then, so nothing
/// here depends on [context] after the page is open.
Future<void> showActiveWorkout(
  BuildContext context,
  Workout workout, {
  required ActiveWorkoutController controller,
  required ExerciseService exercises,
  required ReferenceDataService muscleGroups,
  required ReferenceDataService equipmentTypes,
}) async {
  final messenger = ScaffoldMessenger.of(context);
  final navigator = Navigator.of(context);
  final result = await navigator.push<ActiveWorkoutResult>(
    MaterialPageRoute(
      builder: (_) => ActiveWorkoutPage(
        workout: workout,
        service: controller.service,
        exercises: exercises,
        muscleGroups: muscleGroups,
        equipmentTypes: equipmentTypes,
      ),
    ),
  );
  final finished = result?.withRecords;
  if (result != null) {
    if (finished == null) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(result.message)));
    }
    controller.replace(null);
  }
  controller.reportPageClosed();
  // The bar and the card already show no workout when the finish screen opens.
  if (result != null && finished != null) {
    controller.reportRecords();
    unawaited(
      navigator.push(
        MaterialPageRoute<void>(
          builder: (_) => WorkoutFinishPage(
            workout: finished,
            message: result.message,
            exercises: exercises,
          ),
        ),
      ),
    );
  }
  await controller.refresh();
}
