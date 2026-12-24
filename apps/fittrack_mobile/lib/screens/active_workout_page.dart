import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/semantics.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/forgotten_workout_dialog.dart';
import '../widgets/rest_timer_bar.dart';
import '../widgets/routine_update_dialog.dart';
import '../widgets/workout_exercise_card.dart';
import 'exercise_picker_page.dart';

/// What the workout page closes with: the message to show, and the finished
/// workout when it set a personal record.
typedef ActiveWorkoutResult = ({String message, Workout? withRecords});

/// The workout in progress: exercises with set rows, the elapsed time, the rest
/// timer, finish and discard. The page closes with an [ActiveWorkoutResult]
/// after a finish or a discard, and with null on Back.
class ActiveWorkoutPage extends StatefulWidget {
  const ActiveWorkoutPage({
    super.key,
    required this.workout,
    required this.service,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
    this.restTimerPreference = const SecureRestTimerPreference(),
  });

  final Workout workout;
  final WorkoutService service;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;
  final RestTimerPreference restTimerPreference;

  @override
  State<ActiveWorkoutPage> createState() => _ActiveWorkoutPageState();
}

class _ActiveWorkoutPageState extends State<ActiveWorkoutPage> {
  static const _busyReason = 'Promjena je u toku.';
  static const _finishReason =
      'Završi bar jednu seriju da bi mogao završiti trening.';

  late Workout _workout = widget.workout;
  late List<WorkoutExercise> _exercises = widget.workout.exercises;
  final _restTimer = RestTimerController();
  bool _isLoadingRestTimer = true;
  late final Timer _ticker;
  Duration _elapsed = Duration.zero;
  bool _isBusy = false;

  @override
  void initState() {
    super.initState();
    _updateElapsed();
    _ticker = Timer.periodic(const Duration(seconds: 1), (_) {
      setState(_updateElapsed);
    });
    _loadRestTimer();
    if (widget.workout.isForgotten) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _askAboutForgotten());
    }
  }

  Future<void> _askAboutForgotten() async {
    final choice = await showForgottenWorkoutDialog(context, _workout);
    if (choice == null || !mounted) {
      return;
    }
    if (choice.isDiscard) {
      await _discard();
    } else {
      await _close(endMode: choice.endMode!, endedAt: choice.endedAt);
    }
  }

  Future<void> _loadRestTimer() async {
    try {
      final settings = await widget.restTimerPreference.read();
      if (mounted) {
        _restTimer
          ..seconds = settings.seconds
          ..isEnabled = settings.isEnabled;
      }
    } on RestTimerPreferenceException {
      _showMessage('Postavku tajmera nije moguće učitati.');
    } finally {
      if (mounted) {
        setState(() => _isLoadingRestTimer = false);
      }
    }
  }

  void _setRestTimerEnabled(bool isEnabled) {
    _restTimer.isEnabled = isEnabled;
    _saveRestTimer(widget.restTimerPreference.writeEnabled(isEnabled));
  }

  void _setRestSeconds(int seconds) {
    _restTimer.seconds = seconds;
    _saveRestTimer(widget.restTimerPreference.writeSeconds(seconds));
  }

  /// The new choice already applies on this page; a failure only means it will
  /// not be remembered.
  Future<void> _saveRestTimer(Future<void> write) async {
    try {
      await write;
    } on RestTimerPreferenceException {
      _showMessage('Postavku tajmera nije moguće sačuvati.');
    }
  }

  @override
  void dispose() {
    _ticker.cancel();
    _restTimer.dispose();
    super.dispose();
  }

  void _updateElapsed() {
    _elapsed = DateTime.now().toUtc().difference(_workout.startedAt);
  }

  void _apply(Workout workout) {
    if (!mounted) {
      return;
    }
    setState(() {
      _workout = workout;
      _exercises = workout.exercises;
    });
  }

  void _showMessage(String message) {
    if (!mounted) {
      return;
    }
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  /// Runs a change of the workout that blocks the page; a failure shows the
  /// server's message.
  Future<bool> _run(Future<Workout> Function() change) async {
    setState(() => _isBusy = true);
    try {
      _apply(await change());
      return true;
    } on ApiException catch (error) {
      _showMessage(error.message);
      return false;
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
  }

  late final _setActions = WorkoutSetActions(
    add: (exercise, values) async {
      final workout = await widget.service.addSet(
        _workout.id,
        exercise.id,
        setType: values.setType,
        weightKg: values.weightKg,
        reps: values.reps,
        isUnilateral: values.isUnilateral,
        repsLeft: values.repsLeft,
        repsRight: values.repsRight,
        rir: values.rir,
      );
      _apply(workout);
      return workout.exercises
          .firstWhere((item) => item.id == exercise.id)
          .sets
          .last
          .id;
    },
    update: (exercise, setId, values) async => _apply(
      await widget.service.updateSet(
        _workout.id,
        exercise.id,
        setId,
        setType: values.setType,
        weightKg: values.weightKg,
        reps: values.reps,
        isUnilateral: values.isUnilateral,
        repsLeft: values.repsLeft,
        repsRight: values.repsRight,
        rir: values.rir,
      ),
    ),
    complete: (exercise, setId) async => _apply(
      await widget.service.completeSet(_workout.id, exercise.id, setId),
    ),
    uncomplete: (exercise, setId) async => _apply(
      await widget.service.uncompleteSet(_workout.id, exercise.id, setId),
    ),
    remove: (exercise, setId) async =>
        _apply(await widget.service.removeSet(_workout.id, exercise.id, setId)),
    onCompleted: _restTimer.start,
  );

  /// Opens the exercise picker and answers with the chosen exercise, or null on
  /// Back or when the reference data could not be loaded (the message is shown).
  Future<Exercise?> _pickExercise() async {
    setState(() => _isBusy = true);
    final List<ReferenceOption> muscleGroups;
    final List<ReferenceOption> equipmentTypes;
    try {
      final options = await Future.wait([
        widget.muscleGroups.listAll(),
        widget.equipmentTypes.listAll(),
      ]);
      muscleGroups = options[0];
      equipmentTypes = options[1];
    } on ApiException catch (error) {
      _showMessage(error.message);
      if (mounted) {
        setState(() => _isBusy = false);
      }
      return null;
    }
    if (!mounted) {
      return null;
    }
    setState(() => _isBusy = false);

    return Navigator.of(context).push<Exercise>(
      MaterialPageRoute(
        builder: (_) => ExercisePickerPage(
          service: widget.exercises,
          muscleGroups: muscleGroups,
          equipmentTypes: equipmentTypes,
        ),
      ),
    );
  }

  Future<void> _addExercise() async {
    final exercise = await _pickExercise();
    if (exercise == null || !mounted) {
      return;
    }
    await _run(() => widget.service.addExercise(_workout.id, exercise.id));
  }

  Future<void> _swapExercise(WorkoutExercise current) async {
    final replacement = await _pickExercise();
    if (replacement == null || !mounted) {
      return;
    }
    if (_exercises.any((item) => item.exerciseId == replacement.id)) {
      _showMessage('Vježba je već u treningu.');
      return;
    }
    final logged = current.sets.length;
    final confirmed = await showConfirmDialog(
      context,
      title: 'Zamijeniti vježbu?',
      message: logged > 0
          ? '${current.exerciseName} bit će zamijenjena vježbom '
                '${replacement.name}. Upisane serije ove vježbe ($logged) '
                'bit će odbačene.'
          : '${current.exerciseName} bit će zamijenjena vježbom '
                '${replacement.name}.',
      confirmLabel: 'Zamijeni',
    );
    if (!confirmed || !mounted) {
      return;
    }
    if (await _run(
      () =>
          widget.service.swapExercise(_workout.id, current.id, replacement.id),
    )) {
      _showMessage('Vježba je zamijenjena: ${replacement.name}.');
    }
  }

  Future<void> _removeExercise(WorkoutExercise exercise) async {
    final hasSets = exercise.sets.isNotEmpty;
    final confirmed = await showConfirmDialog(
      context,
      title: 'Ukloniti vježbu?',
      message: hasSets
          ? '${exercise.exerciseName} i njene zabilježene serije bit će '
                'uklonjene iz treninga.'
          : '${exercise.exerciseName} bit će uklonjena iz treninga.',
      confirmLabel: 'Ukloni',
    );
    if (!confirmed || !mounted) {
      return;
    }
    await _run(() => widget.service.removeExercise(_workout.id, exercise.id));
  }

  /// Moves the card at once and tells the server; the order is only for this
  /// workout and never changes the plan. A failure puts the old order back.
  Future<void> _reorder(int from, int to) async {
    if (to < 0 || to >= _exercises.length || from == to) {
      return;
    }
    final before = _exercises;
    final moved = [...before];
    moved.insert(to, moved.removeAt(from));
    setState(() {
      _exercises = moved;
      _isBusy = true;
    });
    try {
      _apply(
        await widget.service.reorder(_workout.id, [
          for (final item in moved) item.id,
        ]),
      );
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _exercises = before);
      }
      _showMessage(error.message);
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
  }

  Future<void> _finish() async {
    final sets = _workout.completedSetCount;
    final confirmed = await showConfirmDialog(
      context,
      title: 'Završiti trening?',
      message: 'Trajanje: ${formatElapsed(_elapsed)}. Završenih serija: $sets.',
      confirmLabel: 'Završi',
    );
    if (!confirmed || !mounted) {
      return;
    }
    await _close(endMode: WorkoutEndModes.now);
  }

  /// Finishes a confirmed workout, asking about the routine first when it has
  /// swaps to take over.
  Future<void> _close({required String endMode, DateTime? endedAt}) async {
    final sets = _workout.completedSetCount;
    var updateRoutine = false;
    if (_workout.routineUpdateOptions.isNotEmpty) {
      // Dismissing the dialog (outside tap or Back) leaves the workout open.
      final choice = await showRoutineUpdateDialog(
        context,
        _workout.routineUpdateOptions,
      );
      if (choice == null || !mounted) {
        return;
      }
      updateRoutine = choice;
    }
    final navigator = Navigator.of(context);
    if (await _run(
      () => widget.service.finish(
        _workout.id,
        updateRoutine: updateRoutine,
        endMode: endMode,
        endedAt: endedAt,
      ),
    )) {
      navigator.pop<ActiveWorkoutResult>((
        message:
            'Trening je završen. Završenih serija: $sets.'
            '${updateRoutine ? ' Rutina je ažurirana.' : ''}',
        withRecords: _workout.finalRecords.isEmpty ? null : _workout,
      ));
    }
  }

  Future<void> _discard() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Odbaciti trening?',
      message:
          'Trening neće biti sačuvan u historiji, a zabilježene serije se '
          'neće računati.',
      confirmLabel: 'Odbaci',
    );
    if (!confirmed || !mounted) {
      return;
    }
    final navigator = Navigator.of(context);
    if (await _run(() => widget.service.discard(_workout.id))) {
      navigator.pop<ActiveWorkoutResult>((
        message: 'Trening je odbačen.',
        withRecords: null,
      ));
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final canFinish = _workout.completedSetCount > 0 && !_isBusy;

    return Scaffold(
      appBar: PageAppBar(
        title: _workout.name,
        blockedReason: _isBusy ? _busyReason : null,
        actions: [
          IconButton(
            icon: const Icon(Icons.delete_outline),
            tooltip: _isBusy ? _busyReason : 'Odbaci trening',
            onPressed: _isBusy ? null : _discard,
          ),
        ],
      ),
      body: SafeArea(
        bottom: false,
        child: Column(
          children: [
            _buildSummary(theme, canFinish),
            Expanded(child: _buildList()),
            RestTimerBar(
              controller: _restTimer,
              isLoading: _isLoadingRestTimer,
              onEnabledChanged: _setRestTimerEnabled,
              onSecondsChanged: _setRestSeconds,
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildSummary(ThemeData theme, bool canFinish) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  '${formatElapsed(_elapsed)} · '
                  'serija: ${_workout.completedSetCount}',
                  style: theme.textTheme.titleLarge,
                ),
              ),
              FilledButton(
                onPressed: canFinish ? _finish : null,
                child: const Text('Završi'),
              ),
            ],
          ),
          if (_workout.completedSetCount == 0)
            Text(_finishReason, style: theme.textTheme.bodySmall),
        ],
      ),
    );
  }

  Widget _buildList() {
    return ReorderableListView(
      buildDefaultDragHandles: false,
      onReorderItem: _reorder,
      footer: Padding(
        padding: const EdgeInsets.all(12),
        child: _buildAddExercise(),
      ),
      children: [
        for (var i = 0; i < _exercises.length; i++)
          Semantics(
            key: ValueKey('${_exercises[i].id}-${_exercises[i].exerciseId}'),
            customSemanticsActions: {
              if (i > 0)
                const CustomSemanticsAction(label: 'Pomjeri vježbu gore'): () =>
                    _reorder(i, i - 1),
              if (i < _exercises.length - 1)
                const CustomSemanticsAction(
                  label: 'Pomjeri vježbu dolje',
                ): () =>
                    _reorder(i, i + 1),
            },
            child: WorkoutExerciseCard(
              exercise: _exercises[i],
              exercises: widget.exercises,
              actions: _setActions,
              canMoveUp: i > 0 && !_isBusy,
              canMoveDown: i < _exercises.length - 1 && !_isBusy,
              onMove: (direction) => _reorder(i, i + direction),
              canSwap: !_isBusy,
              onSwap: () => _swapExercise(_exercises[i]),
              onRemove: () => _removeExercise(_exercises[i]),
              dragHandle: (child) => ReorderableDelayedDragStartListener(
                index: i,
                enabled: !_isBusy,
                child: child,
              ),
            ),
          ),
      ],
    );
  }

  Widget _buildAddExercise() {
    final isFull = _exercises.length >= WorkoutValidators.maxExercises;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        OutlinedButton.icon(
          onPressed: isFull || _isBusy ? null : _addExercise,
          icon: const Icon(Icons.add),
          label: const Text('Dodaj vježbu'),
        ),
        if (isFull)
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text(
              'Trening može imati najviše '
              '${WorkoutValidators.maxExercises} vježbi.',
              style: Theme.of(context).textTheme.bodySmall,
              textAlign: TextAlign.center,
            ),
          ),
      ],
    );
  }
}
