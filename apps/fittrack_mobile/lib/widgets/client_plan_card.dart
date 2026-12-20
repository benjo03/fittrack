import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// One purchase in a list: the plan, the other party, the status and the money.
class ClientPlanCard extends StatelessWidget {
  const ClientPlanCard({
    super.key,
    required this.item,
    required this.showClient,
    required this.onTap,
  });

  final ClientPlanListItem item;

  /// A trainer sees the client's name; a client sees the trainer's.
  final bool showClient;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final money = item.isRefunded
        ? 'Vraćeno: ${PriceFormat.format(item.refundedAmount)}'
        : item.isPaid
        ? 'Plaćeno: ${PriceFormat.format(item.amount)}'
        : 'Nije plaćeno';
    final period = item.startDate != null && item.endDate != null
        ? 'Period: ${formatDate(item.startDate!)} – ${formatDate(item.endDate!)}'
        : null;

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
              Row(
                children: [
                  Expanded(
                    child: Text(
                      item.planName,
                      style: theme.textTheme.titleMedium,
                    ),
                  ),
                  Chip(label: Text(ClientPlanStatuses.label(item.status))),
                ],
              ),
              Text(
                showClient
                    ? 'Klijent: ${item.clientName}'
                    : 'Trener: ${item.trainerName}',
                style: theme.textTheme.bodyMedium,
              ),
              Text(money, style: theme.textTheme.bodyMedium),
              if (period != null)
                Text(period, style: theme.textTheme.bodyMedium),
              Text(
                'Zahtjev poslan: ${formatDateTime(item.createdAt)}',
                style: theme.textTheme.bodySmall,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
