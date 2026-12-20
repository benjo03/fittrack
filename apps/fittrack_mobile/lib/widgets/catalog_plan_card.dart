import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'rating_line.dart';

/// One plan of the catalog; tapping it opens the details.
class CatalogPlanCard extends StatelessWidget {
  const CatalogPlanCard({super.key, required this.plan, required this.onTap});

  final CatalogPlan plan;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(plan.name, style: theme.textTheme.titleMedium),
              const SizedBox(height: 4),
              Text(
                '${plan.splitTypeName} · ${plan.durationWeeks} sedmica · '
                '${plan.workoutCount} treninga',
                style: theme.textTheme.bodyMedium,
              ),
              Text(
                'Trener: ${plan.trainerName}',
                style: theme.textTheme.bodyMedium,
              ),
              const SizedBox(height: 8),
              Row(
                children: [
                  Expanded(
                    child: RatingLine(
                      average: plan.averageRating,
                      count: plan.reviewCount,
                    ),
                  ),
                  Text(
                    PriceFormat.format(plan.price),
                    style: theme.textTheme.titleMedium?.copyWith(
                      color: theme.colorScheme.primary,
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
