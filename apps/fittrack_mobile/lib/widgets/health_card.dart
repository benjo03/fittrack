import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/health_log_page.dart';
import 'load_error_view.dart';

/// The "Zdravlje" card of a client's Početna: the last entry and the goal, and
/// the way into the health log. It reads the server again after the log was
/// open.
class HealthCard extends StatefulWidget {
  const HealthCard({super.key, required this.service, this.onReturned});

  final HealthService service;

  /// Called after the health log was closed.
  final VoidCallback? onReturned;

  @override
  State<HealthCard> createState() => _HealthCardState();
}

class _HealthCardState extends State<HealthCard> {
  HealthLogEntry? _latest;
  Goal? _goal;
  bool _isLoading = true;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final results = await Future.wait<Object?>([
        widget.service.list(page: 1, pageSize: 1),
        widget.service.currentGoal(),
      ]);
      if (mounted) {
        setState(() {
          _latest =
              (results[0]! as PagedResult<HealthLogEntry>).items.firstOrNull;
          _goal = results[1] as Goal?;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isLoading = false);
      }
    }
  }

  Future<void> _open() async {
    await Navigator.of(context).push<void>(
      MaterialPageRoute(builder: (_) => HealthLogPage(service: widget.service)),
    );
    if (mounted) {
      widget.onReturned?.call();
      await _load();
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('Zdravlje', style: theme.textTheme.titleMedium),
            const SizedBox(height: 8),
            ..._content(),
            const SizedBox(height: 8),
            FilledButton.icon(
              onPressed: _open,
              icon: const Icon(Icons.monitor_weight_outlined),
              label: const Text('Dnevnik zdravlja'),
            ),
          ],
        ),
      ),
    );
  }

  List<Widget> _content() {
    if (_isLoading && _latest == null && _goal == null) {
      return const [Center(child: CircularProgressIndicator())];
    }
    final error = _error;
    if (error != null) {
      return [LoadErrorView(message: error, onRetry: _load)];
    }
    final latest = _latest;
    final goal = _goal;
    return [
      Text(
        latest == null
            ? 'Još nemate unosa težine i kalorija.'
            : 'Posljednji unos: ${formatDate(latest.date)} · '
                  '${WorkoutFormat.weight(latest.weightKg)} kg · '
                  '${latest.caloriesKcal} kcal',
      ),
      const SizedBox(height: 4),
      Text(
        goal == null
            ? 'Cilj još nije odabran.'
            : 'Cilj: ${GoalTypes.label(goal.goalType)}',
      ),
    ];
  }
}
