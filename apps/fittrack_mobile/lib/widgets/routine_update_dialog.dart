import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Offers to copy the swapped exercises into the own plan the workout came
/// from. It answers true to update the plan, false to leave it as it is and
/// null when the dialog is dismissed, which means the workout is not finished.
Future<bool?> showRoutineUpdateDialog(
  BuildContext context,
  List<RoutineUpdateOption> options,
) {
  return showDialog<bool>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('Ažurirati rutinu?'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'U ovom treningu zamijenjene su vježbe iz tvog plana. '
              'Serije u planu ostaju kakve jesu.',
            ),
            const SizedBox(height: 12),
            for (final option in options)
              Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Text(
                  '${option.planExerciseName} → ${option.workoutExerciseName}',
                  style: Theme.of(dialogContext).textTheme.titleSmall,
                ),
              ),
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(dialogContext).pop(false),
          child: const Text('Ostavi plan kako jeste'),
        ),
        FilledButton(
          onPressed: () => Navigator.of(dialogContext).pop(true),
          child: const Text('Ažuriraj rutinu'),
        ),
      ],
    ),
  );
}
