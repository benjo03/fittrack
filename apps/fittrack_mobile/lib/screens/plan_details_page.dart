import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/rating_line.dart';
import 'trainer_profile_page.dart';

/// The details of one catalog plan: the plan, its trainer and, per workout, the
/// exercises. A workout's exercise images load only when it is expanded.
class PlanDetailsPage extends StatefulWidget {
  const PlanDetailsPage({
    super.key,
    required this.catalog,
    required this.exercises,
    required this.planId,
    required this.trainerId,
    required this.title,
  });

  final PlanCatalogService catalog;
  final ExerciseService exercises;

  /// Used only in calls to the API, never shown.
  final int planId;
  final int trainerId;
  final String title;

  @override
  State<PlanDetailsPage> createState() => _PlanDetailsPageState();
}

class _PlanDetailsPageState extends State<PlanDetailsPage> {
  PlanDetails? _plan;
  TrainerProfile? _trainer;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  /// The plan and the trainer load in parallel. A trainer that cannot be read
  /// does not block the plan; the trainer card then just is not tappable.
  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final results = await Future.wait<Object?>([
        widget.catalog.details(widget.planId),
        widget.catalog
            .trainer(widget.trainerId)
            .then<TrainerProfile?>((profile) => profile)
            .catchError(
              (Object _) => null,
              test: (error) => error is ApiException,
            ),
      ]);
      if (!mounted) {
        return;
      }
      setState(() {
        _plan = results[0] as PlanDetails;
        _trainer = results[1] as TrainerProfile?;
      });
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  void _openTrainer() {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => TrainerProfilePage(
          catalog: widget.catalog,
          exercises: widget.exercises,
          trainerId: widget.trainerId,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final plan = _plan;

    return Scaffold(
      appBar: PageAppBar(title: widget.title),
      body: SafeArea(
        child: plan != null
            ? _buildDetails(Theme.of(context), plan)
            : _error != null
            ? LoadErrorView(message: _error!, onRetry: _load)
            : const Center(child: CircularProgressIndicator()),
      ),
    );
  }

  Widget _buildDetails(ThemeData theme, PlanDetails plan) {
    final hasHiddenSets = plan.workouts.any(
      (workout) => workout.exercises.any((exercise) => exercise.sets == null),
    );
    final description = plan.description?.trim() ?? '';
    final trainer = _trainer;

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(plan.name, style: theme.textTheme.headlineSmall),
        const SizedBox(height: 4),
        Text(
          '${plan.splitTypeName} · ${plan.durationWeeks} sedmica · '
          '${plan.workouts.length} treninga',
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
              style: theme.textTheme.titleLarge?.copyWith(
                color: theme.colorScheme.primary,
              ),
            ),
          ],
        ),
        if (description.isNotEmpty) ...[
          const SizedBox(height: 16),
          Text(description, style: theme.textTheme.bodyMedium),
        ],
        const SizedBox(height: 16),
        Card(
          child: ListTile(
            leading: const Icon(Icons.person_outline),
            title: Text('Trener: ${plan.trainerName}'),
            subtitle: trainer == null
                ? null
                : Text(
                    RatingFormat.text(
                      trainer.averageRating,
                      trainer.reviewCount,
                    ),
                  ),
            trailing: trainer == null ? null : const Icon(Icons.chevron_right),
            onTap: trainer == null ? null : _openTrainer,
          ),
        ),
        const SizedBox(height: 16),
        Text('Treninzi', style: theme.textTheme.titleMedium),
        const SizedBox(height: 8),
        for (final workout in plan.workouts)
          _WorkoutTile(workout: workout, exercises: widget.exercises),
        if (hasHiddenSets)
          Padding(
            padding: const EdgeInsets.only(top: 8),
            child: Text(
              'Serije i ponavljanja vidljivi su nakon kupovine plana.',
              style: theme.textTheme.bodySmall?.copyWith(
                color: theme.colorScheme.onSurfaceVariant,
              ),
            ),
          ),
      ],
    );
  }
}

/// A workout that opens to its exercises. [ExpansionTile] builds its children
/// only while open, so the exercise images are fetched on the first expand and
/// then come from the service cache.
class _WorkoutTile extends StatelessWidget {
  const _WorkoutTile({required this.workout, required this.exercises});

  final PlanDetailsWorkout workout;
  final ExerciseService exercises;

  static const _imageSize = 48.0;

  String _setsText(List<PlanDetailsSet> sets) => sets
      .map(
        (set) =>
            RepsFormat.format(set.targetReps, set.targetRepsMax) +
            (set.isWarmUp ? ' (zagrijavanje)' : ''),
      )
      .join(' · ');

  @override
  Widget build(BuildContext context) {
    final count = workout.exercises.length;

    return Card(
      child: ExpansionTile(
        title: Text(workout.name),
        subtitle: Text('Vježbi: $count'),
        shape: const Border(),
        collapsedShape: const Border(),
        children: [
          for (final exercise in workout.exercises)
            ListTile(
              leading: ExerciseImage(
                service: exercises,
                imageUrl: exercise.imageUrl,
                size: _imageSize,
              ),
              title: Text(exercise.name),
              subtitle: Text(
                exercise.sets == null
                    ? exercise.muscleGroupName
                    : '${exercise.muscleGroupName}\n${_setsText(exercise.sets!)}',
              ),
              isThreeLine: exercise.sets != null,
            ),
        ],
      ),
    );
  }
}
