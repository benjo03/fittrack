import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'plan_item_toolbar.dart';

/// One exercise of a workout in the plan editor: its image and name, a menu,
/// and a compact table with one row per set.
///
/// The card changes nothing itself. Every change goes to the editor through
/// the callbacks, which also own undo and the dirty state.
class PlanExerciseCard extends StatelessWidget {
  const PlanExerciseCard({
    super.key,
    required this.exercise,
    required this.index,
    required this.count,
    required this.path,
    required this.exercises,
    required this.errorOf,
    required this.onMove,
    required this.onReplace,
    required this.onRemove,
    required this.onUnilateralChanged,
    required this.onAddSet,
    required this.onRemoveSet,
    required this.onMoveSet,
    required this.onReorderSets,
    required this.onToggleSetType,
    required this.onSetEdited,
  });

  static const columns = [
    SetColumn('Ponavljanja od'),
    SetColumn('do'),
    SetColumn('RIR'),
  ];

  final PlanExerciseDraft exercise;
  final int index;
  final int count;

  /// The server's name of this exercise, for example `workouts[0].exercises[1]`.
  final String path;
  final ExerciseService exercises;

  /// The message of a field path, or null.
  final String? Function(String path) errorOf;

  final ValueChanged<int> onMove;
  final VoidCallback onReplace;
  final VoidCallback onRemove;
  final ValueChanged<bool> onUnilateralChanged;
  final VoidCallback onAddSet;
  final ValueChanged<int> onRemoveSet;
  final void Function(int index, int delta) onMoveSet;
  final void Function(int oldIndex, int newIndex) onReorderSets;
  final ValueChanged<int> onToggleSetType;

  /// A number of a set was typed.
  final VoidCallback onSetEdited;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final sets = exercise.sets;
    var workingNumber = 0;
    final labels = [
      for (final set in sets) set.isWarmUp ? 'W' : '${++workingNumber}',
    ];

    return Card(
      color: theme.colorScheme.surfaceContainerHighest,
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _buildHeader(context, theme),
            if (errorOf('$path.exerciseId') case final message?)
              _ErrorText(message),
            const SizedBox(height: 12),
            SetTableHeader(columns: columns),
            ReorderableListView(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              buildDefaultDragHandles: false,
              onReorderItem: onReorderSets,
              children: [
                for (var s = 0; s < sets.length; s++)
                  KeyedSubtree(
                    key: ValueKey(sets[s].key),
                    child: ReorderableDelayedDragStartListener(
                      index: s,
                      child: _buildSet(context, s, labels[s]),
                    ),
                  ),
              ],
            ),
            if (errorOf('$path.sets') case final message?) _ErrorText(message),
            const SizedBox(height: 8),
            PlanAddButton(
              label: 'Dodaj seriju',
              fullWidth: true,
              disabledReason: sets.length >= PlanLimits.maxSetsPerExercise
                  ? PlanReasons.maxSets
                  : null,
              onPressed: onAddSet,
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildHeader(BuildContext context, ThemeData theme) {
    return ReorderableDelayedDragStartListener(
      index: index,
      child: Row(
        children: [
          ExerciseImage(
            service: exercises,
            imageUrl: exercise.imageUrl,
            size: 48,
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(exercise.exerciseName, style: theme.textTheme.titleMedium),
                Text(
                  exercise.muscleGroupName,
                  style: theme.textTheme.bodySmall,
                ),
              ],
            ),
          ),
          PopupMenuButton<_ExerciseAction>(
            tooltip: 'Izbornik vježbe',
            onSelected: (action) => switch (action) {
              _ExerciseAction.moveUp => onMove(-1),
              _ExerciseAction.moveDown => onMove(1),
              _ExerciseAction.unilateral => onUnilateralChanged(
                !exercise.isAllUnilateral,
              ),
              _ExerciseAction.replace => onReplace(),
              _ExerciseAction.remove => onRemove(),
            },
            itemBuilder: (_) => [
              PopupMenuItem(
                value: _ExerciseAction.moveUp,
                enabled: index > 0,
                child: Text(
                  index > 0
                      ? 'Pomjeri gore'
                      : 'Pomjeri gore (već je prva u treningu)',
                ),
              ),
              PopupMenuItem(
                value: _ExerciseAction.moveDown,
                enabled: index < count - 1,
                child: Text(
                  index < count - 1
                      ? 'Pomjeri dolje'
                      : 'Pomjeri dolje (već je zadnja u treningu)',
                ),
              ),
              CheckedPopupMenuItem(
                value: _ExerciseAction.unilateral,
                checked: exercise.isAllUnilateral,
                child: const Text('Unilateralno za sve serije'),
              ),
              const PopupMenuItem(
                value: _ExerciseAction.replace,
                child: Text('Zamijeni vježbu'),
              ),
              PopupMenuItem(
                value: _ExerciseAction.remove,
                enabled: count > 1,
                child: Text(
                  count > 1
                      ? 'Ukloni vježbu'
                      : 'Ukloni vježbu (trening mora imati barem jednu)',
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Widget _buildSet(BuildContext context, int s, String label) {
    final set = exercise.sets[s];
    final setPath = '$path.sets[$s]';
    final repsError = errorOf('$setPath.targetReps');
    final maxError = errorOf('$setPath.targetRepsMax');
    final rirError = errorOf('$setPath.targetRir');
    final setName = set.isWarmUp ? 'zagrijavanje' : 'serija $label';

    return SetRow(
      dismissKey: ValueKey(('dismiss', set.key)),
      numberLabel: label,
      isWarmUp: set.isWarmUp,
      onToggleType: () => onToggleSetType(s),
      columns: columns,
      canRemove: exercise.sets.length > 1,
      onRemove: () => onRemoveSet(s),
      onRemoveBlocked: () => ScaffoldMessenger.of(context)
        ..hideCurrentSnackBar()
        ..showSnackBar(
          const SnackBar(
            content: Text(PlanReasons.lastSet),
            behavior: SnackBarBehavior.floating,
          ),
        ),
      error: repsError ?? maxError ?? rirError,
      accessibilityActions: {
        if (s > 0) 'Pomjeri seriju gore': () => onMoveSet(s, -1),
        if (s < exercise.sets.length - 1)
          'Pomjeri seriju dolje': () => onMoveSet(s, 1),
        if (exercise.sets.length > 1) 'Ukloni seriju': () => onRemoveSet(s),
      },
      cells: [
        CompactNumberField(
          initialValue: set.targetReps,
          semanticLabel: 'Ponavljanja od, $setName',
          hasError: repsError != null,
          onChanged: (value) {
            set.targetReps = value;
            onSetEdited();
          },
        ),
        CompactNumberField(
          initialValue: set.targetRepsMax,
          semanticLabel: 'Ponavljanja do, $setName, neobavezno',
          hint: '—',
          hasError: maxError != null,
          onChanged: (value) {
            set.targetRepsMax = value;
            onSetEdited();
          },
        ),
        CompactNumberField(
          initialValue: set.targetRir,
          semanticLabel: 'RIR, $setName, neobavezno',
          hint: '—',
          hasError: rirError != null,
          onChanged: (value) {
            set.targetRir = value;
            onSetEdited();
          },
        ),
      ],
    );
  }
}

enum _ExerciseAction { moveUp, moveDown, unilateral, replace, remove }

class _ErrorText extends StatelessWidget {
  const _ErrorText(this.message);

  final String message;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Padding(
      padding: const EdgeInsets.only(top: 4),
      child: Text(
        message,
        style: theme.textTheme.bodySmall?.copyWith(
          color: theme.colorScheme.error,
        ),
      ),
    );
  }
}
