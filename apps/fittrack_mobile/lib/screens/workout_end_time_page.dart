import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';
import '../widgets/workout_duration_field.dart';

/// Changes when a finished workout ended. The page closes with the workout the
/// server answers with.
class WorkoutEndTimePage extends StatefulWidget {
  const WorkoutEndTimePage({
    super.key,
    required this.service,
    required this.workout,
  });

  final WorkoutService service;

  /// A finished workout: [Workout.endedAt] is set.
  final Workout workout;

  @override
  State<WorkoutEndTimePage> createState() => _WorkoutEndTimePageState();
}

class _WorkoutEndTimePageState extends State<WorkoutEndTimePage>
    with ServerForm {
  static const _sendingReason = 'Vrijeme se snima.';
  static const _unchangedReason = 'Vrijeme nije promijenjeno.';

  late final _range = WorkoutEndRange(
    startedAt: widget.workout.startedAt,
    lastSetCompletedAt: widget.workout.lastSetCompletedAt,
    now: DateTime.now(),
  );

  /// The stored duration in whole minutes, as the details page shows it.
  late final _storedMinutes = widget.workout.endedAt!
      .difference(widget.workout.startedAt)
      .inMinutes;

  /// Null while the stored end is left as it is.
  int? _minutes;

  void _choose(int minutes) {
    clearServerError('endedAt');
    setState(() => _minutes = minutes == _storedMinutes ? null : minutes);
  }

  Future<void> _submit() => submitForm({'endedAt'}, () async {
    final updated = await widget.service.updateEndTime(
      widget.workout.id,
      _range.endAfter(_minutes!),
    );
    if (!mounted) {
      return;
    }
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        const SnackBar(content: Text('Vrijeme završetka je sačuvano.')),
      );
    Navigator.of(context).pop(updated);
  });

  @override
  Widget build(BuildContext context) {
    final isDirty = _minutes != null;
    return FormPage(
      title: 'Vrijeme završetka',
      formKey: formKey,
      isDirty: isDirty,
      blockedReason: isSending ? _sendingReason : null,
      children: [
        WorkoutDurationField(
          range: _range,
          minutes: _minutes,
          storedEnd: widget.workout.endedAt,
          onChanged: isSending ? null : _choose,
          errorText: serverError('endedAt'),
        ),
        const SizedBox(height: 16),
        SubmitButton(
          label: 'Sačuvaj',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          disabledReason: isDirty ? null : _unchangedReason,
          error: formError,
        ),
      ],
    );
  }
}
