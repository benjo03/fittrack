import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The "Od" and "Do" dates above a list, with a way to remove each or both.
class DateRangeFilter extends StatelessWidget {
  const DateRangeFilter({
    super.key,
    required this.firstDay,
    required this.lastDay,
    required this.onChanged,
  });

  final DateTime? firstDay;
  final DateTime? lastDay;
  final void Function(DateTime? firstDay, DateTime? lastDay) onChanged;

  /// Why the range cannot be used, or null when it can.
  static String? errorFor(DateTime? firstDay, DateTime? lastDay) =>
      firstDay != null && lastDay != null && lastDay.isBefore(firstDay)
      ? 'Datum "Do" ne može biti prije datuma "Od".'
      : null;

  Future<void> _pick(BuildContext context, {required bool isFirst}) async {
    final today = DateTime.now();
    final current = (isFirst ? firstDay : lastDay) ?? today;
    final picked = await showDatePicker(
      context: context,
      initialDate: current.isAfter(today) ? today : current,
      firstDate: DateTime(2020),
      lastDate: today,
      helpText: isFirst ? 'Početni datum' : 'Završni datum',
    );
    if (picked == null) {
      return;
    }
    onChanged(isFirst ? picked : firstDay, isFirst ? lastDay : picked);
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final error = errorFor(firstDay, lastDay);
    final hasFilter = firstDay != null || lastDay != null;

    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: _dayButton(context, isFirst: true)),
              const SizedBox(width: 8),
              Expanded(child: _dayButton(context, isFirst: false)),
            ],
          ),
          if (error != null)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Text(
                error,
                style: theme.textTheme.bodySmall?.copyWith(
                  color: theme.colorScheme.error,
                ),
              ),
            ),
          Align(
            alignment: Alignment.centerRight,
            child: Tooltip(
              message: hasFilter
                  ? 'Ukloni oba datuma'
                  : 'Datumi nisu odabrani.',
              child: TextButton(
                onPressed: hasFilter ? () => onChanged(null, null) : null,
                child: const Text('Poništi filter'),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _dayButton(BuildContext context, {required bool isFirst}) {
    final label = isFirst ? 'Od' : 'Do';
    final value = isFirst ? firstDay : lastDay;
    return value == null
        ? OutlinedButton.icon(
            onPressed: () => _pick(context, isFirst: isFirst),
            icon: const Icon(Icons.calendar_today),
            label: Text(label),
          )
        : InputChip(
            label: Text('$label: ${formatDate(value)}'),
            onPressed: () => _pick(context, isFirst: isFirst),
            onDeleted: () =>
                onChanged(isFirst ? null : firstDay, isFirst ? lastDay : null),
            deleteButtonTooltipMessage: 'Ukloni datum "$label"',
          );
  }
}
