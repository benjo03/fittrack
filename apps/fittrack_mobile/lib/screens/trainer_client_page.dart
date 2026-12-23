import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/trainer_client_summary.dart';
import 'client_health_log_page.dart';
import 'plan_editor_page.dart';

/// One client of the trainer: the confirmed plans, each of which can be edited,
/// and the way to the health log.
class TrainerClientPage extends StatefulWidget {
  const TrainerClientPage({
    super.key,
    required this.clients,
    required this.content,
    required this.exercises,
    required this.muscleGroups,
    required this.clientId,
    required this.clientName,
  });

  final TrainerClientService clients;
  final PlanStore content;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;

  /// Used only in calls to the API, never shown.
  final int clientId;
  final String clientName;

  @override
  State<TrainerClientPage> createState() => _TrainerClientPageState();
}

class _TrainerClientPageState extends State<TrainerClientPage> {
  TrainerClient? _client;
  List<ReferenceOption>? _muscleGroupOptions;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final results = await Future.wait<Object>([
        widget.clients.get(widget.clientId),
        widget.muscleGroups.listAll(),
      ]);
      if (!mounted) {
        return;
      }
      setState(() {
        _client = results[0] as TrainerClient;
        _muscleGroupOptions = results[1] as List<ReferenceOption>;
      });
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _client = null;
          _error = error.message;
        });
      }
    }
  }

  Future<void> _editPlan(TrainerClientPlan plan) async {
    final messenger = ScaffoldMessenger.of(context);
    final saved = await Navigator.of(context).push<PlanDraft>(
      MaterialPageRoute(
        builder: (_) => PlanEditorPage(
          plans: widget.content,
          exercises: widget.exercises,
          splitTypes: const [],
          muscleGroups: _muscleGroupOptions!,
          planId: plan.clientPlanId,
        ),
      ),
    );
    if (!mounted) {
      return;
    }
    if (saved != null) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(
          const SnackBar(content: Text('Plan klijenta je sačuvan.')),
        );
    }
    // Also after leaving without saving: the purchase may have ended.
    await _load();
  }

  void _openHealthLog() {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => ClientHealthLogPage(
          service: widget.clients,
          clientId: widget.clientId,
          clientName: widget.clientName,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final client = _client;
    final error = _error;

    return Scaffold(
      appBar: PageAppBar(title: widget.clientName),
      body: SafeArea(
        child: client != null
            ? _buildClient(Theme.of(context), client)
            : error != null
            ? LoadErrorView(message: error, onRetry: _load)
            : const Center(child: CircularProgressIndicator()),
      ),
    );
  }

  Widget _buildClient(ThemeData theme, TrainerClient client) => ListView(
    padding: const EdgeInsets.all(16),
    children: [
      TrainerClientSummary(client: client),
      const SizedBox(height: 16),
      OutlinedButton.icon(
        onPressed: _openHealthLog,
        icon: const Icon(Icons.monitor_heart_outlined),
        label: const Text('Dnevnik zdravlja'),
      ),
      const SizedBox(height: 16),
      Text('Aktivni planovi', style: theme.textTheme.titleMedium),
      const SizedBox(height: 8),
      for (final plan in client.plans)
        Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(plan.planName, style: theme.textTheme.titleMedium),
                Text(
                  '${formatDate(plan.startDate)} - ${formatDate(plan.endDate)}',
                  style: theme.textTheme.bodyMedium,
                ),
                Text(
                  TrainerClientSummary.progressText(plan),
                  style: theme.textTheme.bodySmall,
                ),
                const SizedBox(height: 8),
                FilledButton.tonalIcon(
                  onPressed: () => _editPlan(plan),
                  icon: const Icon(Icons.edit_outlined),
                  label: const Text('Uredi plan'),
                ),
              ],
            ),
          ),
        ),
    ],
  );
}
