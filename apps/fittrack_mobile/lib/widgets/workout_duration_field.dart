import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Chooses when a workout ended as its duration in whole minutes: a slider with
/// one-minute buttons. While [minutes] is null nothing is chosen and the field
/// shows [storedEnd] as it is.
class WorkoutDurationField extends StatelessWidget {
  const WorkoutDurationField({
    super.key,
    required this.range,
    required this.minutes,
    required this.onChanged,
    this.storedEnd,
    this.errorText,
  }) : assert(minutes != null || storedEnd != null);

  final WorkoutEndRange range;
  final int? minutes;
  final DateTime? storedEnd;

  /// Null while the field is disabled.
  final ValueChanged<int>? onChanged;
  final String? errorText;

  static const _busyReason = 'Vrijeme se snima.';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final chosen = minutes;
    final end = chosen == null ? storedEnd! : range.endAfter(chosen);
    // The stored duration may lie outside the range; the buttons start from it.
    final current = chosen ?? end.difference(range.startedAt).inMinutes;
    final change = onChanged;
    final canDecrease = change != null && current > range.min;
    final canIncrease = change != null && current < range.max;
    String text(int value) => WorkoutFormat.duration(Duration(minutes: value));
    final error = errorText;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          WorkoutFormat.endLabel(range.startedAt, end),
          style: theme.textTheme.titleMedium,
        ),
        Row(
          children: [
            IconButton(
              icon: const Icon(Icons.remove),
              tooltip: change == null
                  ? _busyReason
                  : canDecrease
                  ? 'Minuta manje'
                  : 'Ne može kraće od posljednje završene serije.',
              onPressed: canDecrease
                  ? () => change(range.clamp(current - 1))
                  : null,
            ),
            Expanded(
              child: Slider(
                value: range.clamp(current).toDouble(),
                min: range.min.toDouble(),
                max: range.max.toDouble(),
                divisions: range.isFixed ? null : range.max - range.min,
                semanticFormatterCallback: (value) => text(value.round()),
                onChanged: change == null || range.isFixed
                    ? null
                    : (value) => change(value.round()),
              ),
            ),
            IconButton(
              icon: const Icon(Icons.add),
              tooltip: change == null
                  ? _busyReason
                  : canIncrease
                  ? 'Minuta više'
                  : 'Dostignuto je najduže trajanje.',
              onPressed: canIncrease
                  ? () => change(range.clamp(current + 1))
                  : null,
            ),
          ],
        ),
        Text(
          range.isFixed
              ? 'Moguće je samo trajanje ${text(range.min)}.'
              : 'Od ${text(range.min)} do ${text(range.max)}.',
          style: theme.textTheme.bodySmall,
        ),
        if (chosen == null && current > range.max)
          Text(
            'Sačuvano trajanje je duže od raspona klizača.',
            style: theme.textTheme.bodySmall,
          ),
        if (error != null)
          Text(
            error,
            style: theme.textTheme.bodySmall?.copyWith(
              color: theme.colorScheme.error,
            ),
          ),
      ],
    );
  }
}
