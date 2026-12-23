import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The name of a client with a letter in front, the last weight and the unread
/// messages. Photos of other users are not available to the app.
class TrainerClientSummary extends StatelessWidget {
  const TrainerClientSummary({super.key, required this.client});

  final TrainerClient client;

  /// `Težina: 82,5 kg (03.01.2027.) · promjena -1,5 kg`.
  static String weightText(TrainerClient client) {
    final weight = client.latestWeightKg;
    final date = client.latestWeightDate;
    if (weight == null || date == null) {
      return 'Nema unosa težine.';
    }
    final text =
        'Težina: ${WorkoutFormat.weight(weight)} kg (${formatDate(date)})';
    final change = client.weightChangeKg;
    if (change == null) {
      return text;
    }
    final sign = change > 0 ? '+' : '';
    return '$text · promjena $sign${WorkoutFormat.weight(change)} kg';
  }

  /// `Dan 3 od 14 · Završenih treninga: 1`.
  static String progressText(TrainerClientPlan plan) =>
      'Dan ${plan.day} od ${plan.totalDays} · '
      'Završenih treninga: ${plan.completedWorkoutCount}';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final name = client.clientName.trim();

    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        CircleAvatar(
          child: Text(name.isEmpty ? '?' : name.substring(0, 1).toUpperCase()),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(client.clientName, style: theme.textTheme.titleMedium),
              Text(weightText(client), style: theme.textTheme.bodySmall),
              if (client.unreadMessageCount > 0)
                Text(
                  'Nepročitane poruke: ${client.unreadMessageCount}',
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.primary,
                  ),
                ),
            ],
          ),
        ),
      ],
    );
  }
}
