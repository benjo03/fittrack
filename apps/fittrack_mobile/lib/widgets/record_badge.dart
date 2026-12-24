import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The trophy of a set, saying which records it holds.
class RecordBadge extends StatelessWidget {
  const RecordBadge({super.key, required this.records});

  final List<String> records;

  static const _iconSize = 18.0;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final color = theme.colorScheme.tertiary;

    return Padding(
      padding: const EdgeInsets.only(top: 4),
      child: Row(
        children: [
          Icon(Icons.emoji_events, size: _iconSize, color: color),
          const SizedBox(width: 6),
          Flexible(
            child: Text(
              RecordTypes.label(records),
              style: theme.textTheme.bodySmall?.copyWith(color: color),
            ),
          ),
        ],
      ),
    );
  }
}
