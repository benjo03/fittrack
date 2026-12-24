import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/workout_history_page.dart';
import '../screens/workout_start_page.dart';
import '../workout/active_workout_controller.dart';
import '../workout/open_active_workout.dart';
import 'load_error_view.dart';

/// The "Trening" card of a client's Početna: starts a workout or resumes the
/// one in progress, which the [controller] reads on every open of this card.
class WorkoutCard extends StatefulWidget {
  const WorkoutCard({
    super.key,
    required this.controller,
    required this.clientPlans,
    required this.personalPlans,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
    this.onReturned,
  });

  final ActiveWorkoutController controller;
  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;

  /// Called after the history opened from this card was closed.
  final VoidCallback? onReturned;

  @override
  State<WorkoutCard> createState() => _WorkoutCardState();
}

class _WorkoutCardState extends State<WorkoutCard> {
  @override
  void initState() {
    super.initState();
    if (!widget.controller.isLoading) {
      unawaited(widget.controller.refresh());
    }
  }

  Future<void> _start() async {
    final started = await Navigator.of(context).push<Workout>(
      MaterialPageRoute(
        builder: (_) => WorkoutStartPage(
          service: widget.controller.service,
          clientPlans: widget.clientPlans,
          personalPlans: widget.personalPlans,
        ),
      ),
    );
    if (started == null || !mounted) {
      return;
    }
    widget.controller.replace(started);
    await showActiveWorkout(
      context,
      started,
      controller: widget.controller,
      exercises: widget.exercises,
      muscleGroups: widget.muscleGroups,
      equipmentTypes: widget.equipmentTypes,
    );
  }

  Future<void> _openHistory() async {
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => WorkoutHistoryPage(
          service: widget.controller.service,
          exercises: widget.exercises,
        ),
      ),
    );
    widget.onReturned?.call();
  }

  Future<void> _resume() => resumeActiveWorkout(
    context,
    controller: widget.controller,
    exercises: widget.exercises,
    muscleGroups: widget.muscleGroups,
    equipmentTypes: widget.equipmentTypes,
  );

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
            ListenableBuilder(
              listenable: widget.controller,
              builder: (context, _) => Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: _content(),
              ),
            ),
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

  List<Widget> _content() {
    final controller = widget.controller;
    final active = controller.active;
    if (controller.isLoading && active == null) {
      return const [Center(child: CircularProgressIndicator())];
    }
    final error = controller.error;
    if (error != null) {
      return [LoadErrorView(message: error, onRetry: controller.refresh)];
    }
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
      Tooltip(
        message: controller.isOpening ? 'Trening se učitava.' : '',
        child: FilledButton.icon(
          onPressed: controller.isOpening ? null : _resume,
          icon: const Icon(Icons.fitness_center),
          label: const Text('Nastavi trening'),
        ),
      ),
    ];
  }
}
