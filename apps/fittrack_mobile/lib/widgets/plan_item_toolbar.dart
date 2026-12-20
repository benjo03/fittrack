import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// The title row of a workout, exercise or set in the plan editor: drag
/// handle, move up, move down and remove. The buttons work next to dragging,
/// which is hard on a small screen.
class PlanItemToolbar extends StatelessWidget {
  const PlanItemToolbar({
    super.key,
    required this.title,
    required this.index,
    required this.count,
    required this.onMove,
    required this.onRemove,
    this.removeReason,
  });

  final String title;
  final int index;
  final int count;

  /// Called with -1 for up and 1 for down.
  final ValueChanged<int> onMove;
  final VoidCallback onRemove;

  /// Why the item cannot be removed; null when it can.
  final String? removeReason;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Row(
      children: [
        Expanded(child: Text(title, style: theme.textTheme.titleSmall)),
        ReorderableDragStartListener(
          index: index,
          child: Tooltip(
            message: 'Prevucite za promjenu redoslijeda',
            child: const Padding(
              padding: EdgeInsets.all(8),
              child: Icon(Icons.drag_handle),
            ),
          ),
        ),
        IconButton(
          icon: const Icon(Icons.arrow_upward),
          tooltip: index == 0 ? 'Već je prvi na listi.' : 'Pomjeri gore',
          onPressed: index == 0 ? null : () => onMove(-1),
        ),
        IconButton(
          icon: const Icon(Icons.arrow_downward),
          tooltip: index == count - 1
              ? 'Već je zadnji na listi.'
              : 'Pomjeri dolje',
          onPressed: index == count - 1 ? null : () => onMove(1),
        ),
        IconButton(
          icon: const Icon(Icons.delete_outline),
          tooltip: removeReason ?? 'Ukloni',
          onPressed: removeReason == null ? onRemove : null,
        ),
      ],
    );
  }
}

/// An add button that is disabled with its reason written under it, because a
/// tooltip cannot be seen on a touch screen.
class PlanAddButton extends StatelessWidget {
  const PlanAddButton({
    super.key,
    required this.label,
    required this.onPressed,
    this.disabledReason,
    this.fullWidth = false,
  });

  final String label;
  final VoidCallback onPressed;
  final String? disabledReason;

  /// Stretches the button over the width of its parent.
  final bool fullWidth;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final reason = disabledReason;

    return Column(
      crossAxisAlignment: fullWidth
          ? CrossAxisAlignment.stretch
          : CrossAxisAlignment.start,
      children: [
        Tooltip(
          message: reason ?? '',
          child: OutlinedButton.icon(
            onPressed: reason == null ? onPressed : null,
            icon: const Icon(Icons.add),
            label: Text(label),
          ),
        ),
        if (reason != null)
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text(
              reason,
              style: theme.textTheme.bodySmall?.copyWith(
                color: theme.colorScheme.onSurfaceVariant,
              ),
            ),
          ),
      ],
    );
  }
}

/// A whole number field of a set. The keyboard and the filter allow digits only.
class PlanNumberField extends StatelessWidget {
  const PlanNumberField({
    super.key,
    required this.label,
    required this.initialValue,
    required this.validator,
    required this.onChanged,
    this.helper,
    this.serverError,
  });

  final String label;
  final int? initialValue;
  final String? Function(String?) validator;
  final ValueChanged<int?> onChanged;
  final String? helper;
  final String? serverError;

  @override
  Widget build(BuildContext context) {
    return TextFormField(
      initialValue: initialValue?.toString() ?? '',
      decoration: InputDecoration(labelText: label, helperText: helper),
      keyboardType: TextInputType.number,
      inputFormatters: [FilteringTextInputFormatter.digitsOnly],
      validator: validator,
      forceErrorText: serverError,
      onChanged: (value) => onChanged(int.tryParse(value.trim())),
    );
  }
}

/// The reasons the editor gives for a disabled button.
abstract final class PlanReasons {
  static const maxWorkouts =
      'Plan može imati najviše ${PlanLimits.maxWorkouts} treninga.';
  static const maxExercises =
      'Trening može imati najviše ${PlanLimits.maxExercisesPerWorkout} vježbi.';
  static const maxSets =
      'Vježba može imati najviše ${PlanLimits.maxSetsPerExercise} serija.';
  static const lastWorkout = 'Plan mora imati barem jedan trening.';
  static const lastSet = 'Vježba mora imati barem jednu seriju.';
}
