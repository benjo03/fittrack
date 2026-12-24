import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Shown after a finish that set at least one personal record: one line per
/// exercise and kind of record, with the best set.
class WorkoutFinishPage extends StatelessWidget {
  const WorkoutFinishPage({
    super.key,
    required this.workout,
    required this.message,
    required this.exercises,
  });

  final Workout workout;

  /// What the finish says, for example how many sets were completed.
  final String message;

  /// Loads the exercise images.
  final ExerciseService exercises;

  static const _imageSize = 40.0;

  static String _setText(WorkoutSet set) {
    final weight = '${WorkoutFormat.weight(set.weightKg)} kg';
    final reps = WorkoutFormat.reps(
      reps: set.reps,
      isUnilateral: set.isUnilateral,
      left: set.repsLeft,
      right: set.repsRight,
    );
    return reps == null ? weight : '$weight × $reps';
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      appBar: const PageAppBar(title: 'Novi lični rekordi'),
      body: SafeArea(
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            Text(message, style: theme.textTheme.titleMedium),
            const SizedBox(height: 12),
            for (final record in workout.finalRecords)
              Card(
                child: ListTile(
                  leading: ExerciseImage(
                    service: exercises,
                    imageUrl: record.exercise.imageUrl,
                    size: _imageSize,
                  ),
                  trailing: Icon(
                    Icons.emoji_events,
                    color: theme.colorScheme.tertiary,
                  ),
                  title: Text(record.exercise.exerciseName),
                  subtitle: Text(
                    '${RecordTypes.title(record.type)}: '
                    '${_setText(record.set)}',
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}
