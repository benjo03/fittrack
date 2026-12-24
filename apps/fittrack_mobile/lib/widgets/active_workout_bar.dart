import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../workout/active_workout_controller.dart';
import '../workout/open_active_workout.dart';

/// The workout in progress above the bottom navigation; nothing when there is
/// none. A tap opens it like "Nastavi trening".
class ActiveWorkoutBar extends StatelessWidget {
  const ActiveWorkoutBar({
    super.key,
    required this.controller,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
  });

  final ActiveWorkoutController controller;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: controller,
      builder: (context, _) {
        final workout = controller.active;
        if (workout == null) {
          return const SizedBox.shrink();
        }
        return _Bar(
          workout: workout,
          isOpening: controller.isOpening,
          onTap: () => resumeActiveWorkout(
            context,
            controller: controller,
            exercises: exercises,
            muscleGroups: muscleGroups,
            equipmentTypes: equipmentTypes,
          ),
        );
      },
    );
  }
}

class _Bar extends StatefulWidget {
  const _Bar({
    required this.workout,
    required this.isOpening,
    required this.onTap,
  });

  final Workout workout;
  final bool isOpening;
  final VoidCallback onTap;

  @override
  State<_Bar> createState() => _BarState();
}

class _BarState extends State<_Bar> {
  static const _dotSize = 10.0;

  late final AppLifecycleListener _lifecycle;
  Timer? _ticker;
  bool _isInBackground = false;
  bool _isOnScreen = true;

  @override
  void initState() {
    super.initState();
    _lifecycle = AppLifecycleListener(
      onHide: () => _setInBackground(true),
      onShow: () => _setInBackground(false),
    );
  }

  // Tickers are off while another page covers this one.
  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    _isOnScreen = TickerMode.valuesOf(context).enabled;
    _updateTicker();
  }

  @override
  void dispose() {
    _ticker?.cancel();
    _lifecycle.dispose();
    super.dispose();
  }

  void _setInBackground(bool isInBackground) {
    setState(() => _isInBackground = isInBackground);
    _updateTicker();
  }

  void _updateTicker() {
    if (_isOnScreen && !_isInBackground) {
      _ticker ??= Timer.periodic(const Duration(seconds: 1), (_) {
        setState(() {});
      });
    } else {
      _ticker?.cancel();
      _ticker = null;
    }
  }

  /// The exercise of the latest completed set, warm-ups included; the first
  /// exercise while no set is completed.
  String get _exerciseName {
    final exercises = widget.workout.exercises;
    if (exercises.isEmpty) {
      return 'Još nema vježbi';
    }
    var current = exercises.first;
    DateTime? latest;
    for (final exercise in exercises) {
      for (final set in exercise.sets) {
        final completedAt = set.completedAt;
        if (completedAt != null &&
            (latest == null || completedAt.isAfter(latest))) {
          latest = completedAt;
          current = exercise;
        }
      }
    }
    return current.exerciseName;
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final elapsed = DateTime.now().toUtc().difference(widget.workout.startedAt);

    return Tooltip(
      message: widget.isOpening ? 'Trening se učitava.' : '',
      child: Material(
        color: theme.colorScheme.surfaceContainerHigh,
        child: InkWell(
          onTap: widget.isOpening ? null : widget.onTap,
          child: SafeArea(
            top: false,
            bottom: false,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
              child: Row(
                children: [
                  Container(
                    width: _dotSize,
                    height: _dotSize,
                    decoration: BoxDecoration(
                      color: theme.colorScheme.primary,
                      shape: BoxShape.circle,
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Trening · ${formatElapsed(elapsed)}',
                          style: theme.textTheme.titleSmall,
                        ),
                        Text(
                          _exerciseName,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: theme.textTheme.bodySmall,
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
