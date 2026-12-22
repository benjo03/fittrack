import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/active_workout_page.dart';
import '../screens/workout_history_page.dart';
import '../screens/workout_start_page.dart';
import 'load_error_view.dart';

/// The "Trening" card of a client's Početna: starts a workout or resumes the
/// one in progress. The server is the only place that knows the active
/// workout, so it is read on every open and nothing is stored on the phone.
class WorkoutCard extends StatefulWidget {
  const WorkoutCard({
    super.key,
    required this.service,
    required this.clientPlans,
    required this.personalPlans,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
    this.onReturned,
  });

  final WorkoutService service;
  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;

  /// Called after a screen opened from this card was closed.
  final VoidCallback? onReturned;

  @override
  State<WorkoutCard> createState() => _WorkoutCardState();
}

class _WorkoutCardState extends State<WorkoutCard> {
  Workout? _active;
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
      final active = await widget.service.active();
      if (mounted) {
        setState(() => _active = active);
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

  Future<void> _start() async {
    final navigator = Navigator.of(context);
    final started = await navigator.push<Workout>(
      MaterialPageRoute(
        builder: (_) => WorkoutStartPage(
          service: widget.service,
          clientPlans: widget.clientPlans,
          personalPlans: widget.personalPlans,
        ),
      ),
    );
    if (started != null && mounted) {
      await _open(started);
    }
  }

  Future<void> _openHistory() async {
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => WorkoutHistoryPage(
          service: widget.service,
          exercises: widget.exercises,
        ),
      ),
    );
    widget.onReturned?.call();
  }

  /// Shows the workout page; what it answers with (finished or discarded) is
  /// shown here, and the card reads the server again.
  Future<void> _open(Workout workout) async {
    final messenger = ScaffoldMessenger.of(context);
    final message = await Navigator.of(context).push<String>(
      MaterialPageRoute(
        builder: (_) => ActiveWorkoutPage(
          workout: workout,
          service: widget.service,
          exercises: widget.exercises,
          muscleGroups: widget.muscleGroups,
          equipmentTypes: widget.equipmentTypes,
        ),
      ),
    );
    if (message != null) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(message)));
    }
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
            Text('Trening', style: theme.textTheme.titleMedium),
            const SizedBox(height: 8),
            ..._content(theme),
            const SizedBox(height: 8),
            OutlinedButton.icon(
              onPressed: _openHistory,
              icon: const Icon(Icons.history),
              label: const Text('Historija treninga'),
            ),
          ],
        ),
      ),
    );
  }

  List<Widget> _content(ThemeData theme) {
    if (_isLoading && _active == null) {
      return const [Center(child: CircularProgressIndicator())];
    }
    if (_error != null) {
      return [LoadErrorView(message: _error!, onRetry: _load)];
    }
    final active = _active;
    if (active == null) {
      return [
        const Text('Trenutno nemate aktivan trening.'),
        const SizedBox(height: 12),
        FilledButton.icon(
          onPressed: _start,
          icon: const Icon(Icons.play_arrow),
          label: const Text('Započni trening'),
        ),
      ];
    }
    return [
      Text(
        '${active.name} je u toku. Započet: ${formatDateTime(active.startedAt.toLocal())}',
      ),
      const SizedBox(height: 12),
      FilledButton.icon(
        onPressed: () => _open(active),
        icon: const Icon(Icons.fitness_center),
        label: const Text('Nastavi trening'),
      ),
    ];
  }
}
