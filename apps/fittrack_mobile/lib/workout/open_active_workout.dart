import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/active_workout_page.dart';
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

/// Shows the workout page; what it answers with (finished or discarded) is
/// shown on the screen below, and the server is read again. The caller may be
/// gone by then, so nothing here depends on [context] after the page is open.
Future<void> showActiveWorkout(
  BuildContext context,
  Workout workout, {
  required ActiveWorkoutController controller,
  required ExerciseService exercises,
  required ReferenceDataService muscleGroups,
  required ReferenceDataService equipmentTypes,
}) async {
  final messenger = ScaffoldMessenger.of(context);
  final message = await Navigator.of(context).push<String>(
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
  if (message != null) {
    messenger
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
    controller.replace(null);
  }
  controller.reportPageClosed();
  await controller.refresh();
}
