import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_duration_field.dart';

/// What the client decided about a forgotten workout.
class ForgottenWorkoutChoice {
  const ForgottenWorkoutChoice.finish(this.endMode, {this.endedAt})
    : isDiscard = false;

  const ForgottenWorkoutChoice.discard()
    : isDiscard = true,
      endMode = null,
      endedAt = null;

  final bool isDiscard;

  /// One of [WorkoutEndModes] when finishing.
  final String? endMode;

  /// The end that follows from the chosen duration of the `Custom` mode.
  final DateTime? endedAt;
}

/// Asks how to close a workout that was left running. Null means: continue it.
Future<ForgottenWorkoutChoice?> showForgottenWorkoutDialog(
  BuildContext context,
  Workout workout,
) => showDialog<ForgottenWorkoutChoice>(
  context: context,
  builder: (_) => _ForgottenWorkoutDialog(workout: workout),
);

class _ForgottenWorkoutDialog extends StatefulWidget {
  const _ForgottenWorkoutDialog({required this.workout});

  final Workout workout;

  @override
  State<_ForgottenWorkoutDialog> createState() =>
      _ForgottenWorkoutDialogState();
}

class _ForgottenWorkoutDialogState extends State<_ForgottenWorkoutDialog> {
  String _mode = WorkoutEndModes.lastSet;

  late final _range = WorkoutEndRange(
    startedAt: widget.workout.startedAt,
    lastSetCompletedAt: widget.workout.lastSetCompletedAt,
    now: DateTime.now(),
  );
  late int _minutes = _range.min;

  @override
  Widget build(BuildContext context) {
    final lastSet = widget.workout.lastSetCompletedAt;
    if (lastSet == null) {
      return AlertDialog(
        title: const Text('Zaboravljen trening'),
        content: const Text(
          'Nijedna serija nije završena, pa se trening ne može završiti. '
          'Možete ga nastaviti ili odbaciti.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(),
            child: const Text('Nastavi trening'),
          ),
          FilledButton(
            onPressed: () =>
                Navigator.of(context)
                    .pop(const ForgottenWorkoutChoice.discard()),
            child: const Text('Odbaci trening'),
          ),
        ],
      );
    }

    final theme = Theme.of(context);
    final startedAt = widget.workout.startedAt;
    final isCustom = _mode == WorkoutEndModes.custom;
    final end = _mode == WorkoutEndModes.lastSet ? lastSet : DateTime.now();

    return AlertDialog(
      title: const Text('Zaboravljen trening'),
      scrollable: true,
      content: SizedBox(
        width: double.maxFinite,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text('Trening je dugo bez aktivnosti. Kada je završio?'),
            RadioGroup<String>(
              groupValue: _mode,
              onChanged: (value) => setState(() => _mode = value!),
              child: const Column(
                children: [
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: WorkoutEndModes.lastSet,
                    title: Text('Vrijeme posljednje serije'),
                  ),
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: WorkoutEndModes.now,
                    title: Text('Sada'),
                  ),
                  RadioListTile<String>(
                    contentPadding: EdgeInsets.zero,
                    value: WorkoutEndModes.custom,
                    title: Text('Odabrano trajanje'),
                  ),
                ],
              ),
            ),
            if (isCustom)
              WorkoutDurationField(
                range: _range,
                minutes: _minutes,
                onChanged: (value) => setState(() => _minutes = value),
              )
            else ...[
              Text('Kraj: ${formatDateTime(end)}'),
              const SizedBox(height: 4),
              Text(
                WorkoutFormat.durationLabel(startedAt, end),
                style: theme.textTheme.bodySmall,
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('Nastavi trening'),
        ),
        FilledButton(
          onPressed: () => Navigator.of(context).pop(
            ForgottenWorkoutChoice.finish(
              _mode,
              endedAt: isCustom ? _range.endAfter(_minutes) : null,
            ),
          ),
          child: const Text('Završi trening'),
        ),
      ],
    );
  }
}
