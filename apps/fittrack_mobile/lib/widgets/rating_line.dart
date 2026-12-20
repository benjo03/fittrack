import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// A star and the rating text; without reviews only the "no ratings yet" text.
class RatingLine extends StatelessWidget {
  const RatingLine({super.key, required this.average, required this.count});

  final double? average;
  final int count;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final hasRating = average != null && count > 0;

    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(
          hasRating ? Icons.star : Icons.star_border,
          size: 18,
          color: hasRating
              ? theme.colorScheme.tertiary
              : theme.colorScheme.outline,
        ),
        const SizedBox(width: 4),
        Flexible(
          child: Text(
            RatingFormat.text(average, count),
            style: theme.textTheme.bodyMedium,
          ),
        ),
      ],
    );
  }
}
