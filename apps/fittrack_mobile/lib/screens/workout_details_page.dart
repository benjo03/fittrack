import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/record_badge.dart';
import 'workout_end_time_page.dart';
import 'workout_set_edit_page.dart';

/// A finished workout: its exercises and sets. A set can be corrected or
/// removed; the totals come from the server after every change.
class WorkoutDetailsPage extends StatefulWidget {
  const WorkoutDetailsPage({
    super.key,
    required this.service,
    required this.exercises,
    required this.id,
    required this.title,
  });

  final WorkoutService service;
  final ExerciseService exercises;

  /// Used only in calls to the API, never shown.
  final int id;
  final String title;

  @override
  State<WorkoutDetailsPage> createState() => _WorkoutDetailsPageState();
}

class _WorkoutDetailsPageState extends State<WorkoutDetailsPage> {
  static const _lastSetReason = 'Trening mora imati bar jednu završenu seriju.';

  Workout? _workout;
  String? _error;
  bool _isRemoving = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final workout = await widget.service.get(widget.id);
      if (mounted) {
        setState(() => _workout = workout);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _edit(
    WorkoutExercise exercise,
    WorkoutSet set,
    String label,
  ) async {
    final updated = await Navigator.of(context).push<Workout>(
      MaterialPageRoute(
        builder: (_) => WorkoutSetEditPage(
          service: widget.service,
          workoutId: widget.id,
          exercise: exercise,
          set: set,
          setLabel: label,
        ),
      ),
    );
    if (updated != null && mounted) {
      setState(() => _workout = updated);
    }
  }

  Future<void> _editEndTime(Workout workout) async {
    final updated = await Navigator.of(context).push<Workout>(
      MaterialPageRoute(
        builder: (_) =>
            WorkoutEndTimePage(service: widget.service, workout: workout),
      ),
    );
    if (updated != null && mounted) {
      setState(() => _workout = updated);
    }
  }

  Future<void> _remove(
    WorkoutExercise exercise,
    WorkoutSet set,
    String label,
  ) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Obrisati seriju?',
      message:
          'Serija "$label" vježbe "${exercise.exerciseName}" bit će trajno '
          'uklonjena iz treninga, a ukupni volumen će se promijeniti.',
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }
    setState(() => _isRemoving = true);
    try {
      final updated = await widget.service.removeSet(
        widget.id,
        exercise.id,
        set.id,
      );
      if (mounted) {
        setState(() => _workout = updated);
        _showMessage('Serija je obrisana.');
      }
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isRemoving = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: PageAppBar(
      title: widget.title,
      blockedReason: _isRemoving ? 'Serija se briše.' : null,
    ),
    body: _buildBody(Theme.of(context)),
  );

  Widget _buildBody(ThemeData theme) {
    final workout = _workout;
    if (workout == null) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: _load);
      }
      return const Center(child: CircularProgressIndicator());
    }

    final ended = workout.endedAt ?? workout.startedAt;
    return ListView(
      padding: const EdgeInsets.all(12),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(4, 4, 4, 8),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                formatDateTime(workout.startedAt),
                style: theme.textTheme.titleMedium,
              ),
              const SizedBox(height: 4),
              Text(
                '${WorkoutFormat.durationLabel(workout.startedAt, ended)} · '
                'Završenih serija: ${workout.completedSetCount} · '
                'Volumen: ${WorkoutFormat.volume(workout.volumeKg)}',
                style: theme.textTheme.bodyMedium,
              ),
              const SizedBox(height: 4),
              Text(
                'Kraj: ${formatDateTime(ended)}',
                style: theme.textTheme.bodyMedium,
              ),
              Tooltip(
                message: _isRemoving ? 'Serija se briše.' : '',
                child: TextButton.icon(
                  onPressed: _isRemoving ? null : () => _editEndTime(workout),
                  icon: const Icon(Icons.schedule),
                  label: const Text('Izmijeni vrijeme završetka'),
                ),
              ),
            ],
          ),
        ),
        for (final exercise in workout.exercises)
          _buildExercise(theme, workout, exercise),
      ],
    );
  }

  Widget _buildExercise(
    ThemeData theme,
    Workout workout,
    WorkoutExercise exercise,
  ) {
    var workingNumber = 0;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                ExerciseImage(
                  service: widget.exercises,
                  imageUrl: exercise.imageUrl,
                  size: 40,
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        exercise.exerciseName,
                        style: theme.textTheme.titleMedium,
                      ),
                      Text(
                        exercise.muscleGroupName,
                        style: theme.textTheme.bodySmall,
                      ),
                    ],
                  ),
                ),
              ],
            ),
            if (exercise.sets.isEmpty)
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Text(
                  'Nema zabilježenih serija.',
                  style: theme.textTheme.bodySmall,
                ),
              ),
            for (final set in exercise.sets)
              _buildSet(
                theme,
                workout,
                exercise,
                set,
                set.isWarmUp ? 'Zagrijavanje' : '${++workingNumber}. serija',
              ),
          ],
        ),
      ),
    );
  }

  Widget _buildSet(
    ThemeData theme,
    Workout workout,
    WorkoutExercise exercise,
    WorkoutSet set,
    String label,
  ) {
    final isLastCompleted = set.isCompleted && workout.completedSetCount == 1;
    final details = [
      if (set.rir != null) 'RIR ${set.rir}',
      if (!set.isCompleted) 'nije završena',
    ].join(' · ');

    final reps = WorkoutFormat.reps(
      reps: set.reps,
      isUnilateral: set.isUnilateral,
      left: set.repsLeft,
      right: set.repsRight,
    );

    return ListTile(
      contentPadding: EdgeInsets.zero,
      dense: true,
      title: Text(
        reps == null
            ? '${WorkoutFormat.weight(set.weightKg)} kg'
            : '${WorkoutFormat.weight(set.weightKg)} kg × $reps',
      ),
      subtitle: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(details.isEmpty ? label : '$label · $details'),
          if (set.records.isNotEmpty) RecordBadge(records: set.records),
        ],
      ),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          IconButton(
            tooltip: _isRemoving ? 'Serija se briše.' : 'Izmijeni seriju',
            icon: const Icon(Icons.edit),
            onPressed: _isRemoving ? null : () => _edit(exercise, set, label),
          ),
          IconButton(
            tooltip: _isRemoving
                ? 'Serija se briše.'
                : isLastCompleted
                ? _lastSetReason
                : 'Obriši seriju',
            icon: const Icon(Icons.delete),
            onPressed: _isRemoving || isLastCompleted
                ? null
                : () => _remove(exercise, set, label),
          ),
        ],
      ),
    );
  }
}
