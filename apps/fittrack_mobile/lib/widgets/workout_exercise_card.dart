import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'record_badge.dart';
import 'unilateral_sides.dart';
import 'workout_number_field.dart';

/// The values of one set as they are sent to the API.
class WorkoutSetValues {
  const WorkoutSetValues({
    required this.setType,
    required this.weightKg,
    required this.reps,
    required this.rir,
    this.isUnilateral = false,
    this.repsLeft,
    this.repsRight,
  });

  final String setType;
  final double weightKg;
  final int? reps;
  final bool isUnilateral;
  final int? repsLeft;
  final int? repsRight;
  final int? rir;

  @override
  bool operator ==(Object other) =>
      other is WorkoutSetValues &&
      other.setType == setType &&
      other.weightKg == weightKg &&
      other.reps == reps &&
      other.isUnilateral == isUnilateral &&
      other.repsLeft == repsLeft &&
      other.repsRight == repsRight &&
      other.rir == rir;

  @override
  int get hashCode => Object.hash(
    setType,
    weightKg,
    reps,
    isUnilateral,
    repsLeft,
    repsRight,
    rir,
  );
}

/// What a card asks the page to do on the server. Each call changes the
/// workout there; a failure is an [ApiException] the card shows.
class WorkoutSetActions {
  const WorkoutSetActions({
    required this.add,
    required this.update,
    required this.complete,
    required this.uncomplete,
    required this.remove,
    required this.onCompleted,
  });

  /// Creates the set and returns its id.
  final Future<int> Function(WorkoutExercise exercise, WorkoutSetValues values)
  add;
  final Future<void> Function(
    WorkoutExercise exercise,
    int setId,
    WorkoutSetValues values,
  )
  update;
  final Future<void> Function(WorkoutExercise exercise, int setId) complete;
  final Future<void> Function(WorkoutExercise exercise, int setId) uncomplete;
  final Future<void> Function(WorkoutExercise exercise, int setId) remove;

  /// Called after a set was completed, to start the rest timer.
  final VoidCallback onCompleted;
}

enum _CardAction { moveUp, moveDown, swap, remove }

/// An exercise of the active workout with its set rows. A set is created on
/// the server when it is completed (it needs its reps then), so a new row lives
/// only on the phone until then. An unticked set stays on the server.
class WorkoutExerciseCard extends StatefulWidget {
  const WorkoutExerciseCard({
    super.key,
    required this.exercise,
    required this.exercises,
    required this.actions,
    required this.canMoveUp,
    required this.canMoveDown,
    required this.onMove,
    required this.canSwap,
    required this.onSwap,
    required this.onRemove,
    required this.dragHandle,
  });

  final WorkoutExercise exercise;
  final ExerciseService exercises;
  final WorkoutSetActions actions;
  final bool canMoveUp;
  final bool canMoveDown;
  final void Function(int direction) onMove;

  /// False while another change of the workout is running.
  final bool canSwap;
  final VoidCallback onSwap;
  final VoidCallback onRemove;

  /// Wraps the card header so a long press starts the drag.
  final Widget Function(Widget child) dragHandle;

  @override
  State<WorkoutExerciseCard> createState() => _WorkoutExerciseCardState();
}

class _Row {
  _Row({
    this.serverId,
    required this.type,
    this.weightText = '',
    this.reps,
    this.isUnilateral = false,
    this.repsLeft,
    this.repsRight,
    this.rir,
    this.isCompleted = false,
  }) : takesHints =
           weightText.isEmpty &&
           reps == null &&
           repsLeft == null &&
           repsRight == null {
    saved = values;
  }

  final Key key = UniqueKey();
  int? serverId;
  String type;
  String weightText;
  int? reps;
  bool isUnilateral;
  int? repsLeft;
  int? repsRight;
  int? rir;
  bool isCompleted;
  bool isSaving = false;
  String? error;

  /// True for a row that started empty: it shows the values of last time as
  /// hints, and completing it takes them over.
  bool takesHints;

  /// Raised to move the focus back to the weight field.
  int weightFocusRequest = 0;

  /// The values the server has for a row with a [serverId].
  late WorkoutSetValues saved;

  double get weight => WorkoutValidators.parseWeight(weightText) ?? 0;

  WorkoutSetValues get values => WorkoutSetValues(
    setType: type,
    weightKg: weight,
    reps: isUnilateral ? null : reps,
    isUnilateral: isUnilateral,
    repsLeft: isUnilateral ? repsLeft : null,
    repsRight: isUnilateral ? repsRight : null,
    rir: rir,
  );

  /// The first problem of the typed values, or null when they are valid.
  String? get validationError =>
      WorkoutValidators.weight(weightText) ??
      (isUnilateral
          ? WorkoutValidators.repsLeft(repsLeft) ??
                WorkoutValidators.repsRight(repsRight)
          : WorkoutValidators.reps(reps)) ??
      WorkoutValidators.rir(rir);
}

class _WorkoutExerciseCardState extends State<WorkoutExerciseCard> {
  static const _thumbnailSize = 40.0;
  static const _sideGap = 4.0;
  static const _columns = [
    SetColumn('Kg', flex: 2),
    SetColumn('Ponavljanja', flex: 2),
    SetColumn('RIR'),
    SetColumn('Gotovo'),
  ];

  late final List<_Row> _rows = _initialRows();

  List<_Row> _initialRows() {
    final exercise = widget.exercise;
    final rows = [
      for (final set in exercise.sets)
        _Row(
          serverId: set.id,
          type: set.setType,
          weightText: _formatWeight(set.weightKg),
          reps: set.reps,
          isUnilateral: set.isUnilateral,
          repsLeft: set.repsLeft,
          repsRight: set.repsRight,
          rir: set.rir,
          isCompleted: set.isCompleted,
        ),
    ];
    for (var i = rows.length; i < exercise.targets.length; i++) {
      final target = exercise.targets[i];
      rows.add(_Row(type: target.setType, isUnilateral: target.isUnilateral));
    }
    if (rows.isEmpty) {
      rows.add(_Row(type: SetTypes.normal));
    }
    return rows;
  }

  /// The text of a saved weight; the field of a bodyweight set stays empty.
  static String _formatWeight(double value) =>
      value == 0 ? '' : WorkoutFormat.weight(value);

  bool get _canAddSet => _rows.length < WorkoutValidators.maxSetsPerExercise;

  void _addSet() {
    final last = _rows.isEmpty ? null : _rows.last;
    setState(
      () => _rows.add(
        _Row(
          type: SetTypes.normal,
          weightText: last?.weightText ?? '',
          reps: last?.reps,
          isUnilateral: last?.isUnilateral ?? false,
          repsLeft: last?.repsLeft,
          repsRight: last?.repsRight,
          rir: last?.rir,
        ),
      ),
    );
  }

  String _messageOf(ApiException error, [String? field]) {
    final fields = error.fieldErrors;
    if (field != null && fields[field] != null) {
      return fields[field]!.join(' ');
    }
    return fields.values.isEmpty ? error.message : fields.values.first.first;
  }

  /// The set of last time that matches the row at [index].
  PreviousSet? _previousFor(int index) {
    final type = _rows[index].type;
    final position = _rows.take(index).where((row) => row.type == type).length;
    return widget.exercise.previous?.setFor(type, position);
  }

  /// Fills the empty fields of the row with the hints it shows.
  void _acceptHints(_Row row) {
    final previous = _previousFor(_rows.indexOf(row));
    if (!row.takesHints || previous == null) {
      return;
    }
    setState(() {
      final weight = previous.weightHint;
      if (row.weightText.trim().isEmpty && weight != null) {
        row.weightText = WorkoutFormat.weight(weight);
      }
      if (row.isUnilateral) {
        row
          ..repsLeft ??= previous.repsLeftHint
          ..repsRight ??= previous.repsRightHint;
      } else {
        row.reps ??= previous.repsHint;
      }
    });
  }

  bool _isUnusualWeight(_Row row) =>
      row.type != SetTypes.warmUp &&
      (widget.exercise.previous?.isUnusualWeight(row.weight) ?? false);

  /// True to save the weight as it is. Otherwise nothing is saved and the
  /// weight field gets the focus.
  Future<bool> _confirmWeight(_Row row) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Provjerite težinu',
      message: 'Jesi li siguran da je ovo ispravna težina?',
      confirmLabel: 'Potvrdi',
      cancelLabel: 'Ispravi',
    );
    if (!confirmed && mounted) {
      setState(() => row.weightFocusRequest++);
    }
    return confirmed && mounted;
  }

  Future<void> _complete(_Row row) async {
    _acceptHints(row);
    final problem = row.validationError;
    if (problem != null) {
      setState(() => row.error = problem);
      return;
    }

    setState(() {
      row.isSaving = true;
      row.error = null;
    });
    try {
      // A weight the server already has was accepted before.
      final isNewWeight =
          row.serverId == null || row.weight != row.saved.weightKg;
      if (isNewWeight && _isUnusualWeight(row) && !await _confirmWeight(row)) {
        return;
      }
      final values = row.values;
      final id = row.serverId;
      if (id == null) {
        row.serverId = await widget.actions.add(widget.exercise, values);
      } else {
        await widget.actions.update(widget.exercise, id, values);
      }
      row.saved = values;
      await widget.actions.complete(widget.exercise, row.serverId!);
      row
        ..isCompleted = true
        ..takesHints = false;
      widget.actions.onCompleted();
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => row.error = _messageOf(error));
      }
    } finally {
      if (mounted) {
        setState(() => row.isSaving = false);
      }
    }
  }

  Future<void> _uncomplete(_Row row) async {
    setState(() {
      row.isSaving = true;
      row.error = null;
    });
    try {
      await widget.actions.uncomplete(widget.exercise, row.serverId!);
      row.isCompleted = false;
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => row.error = _messageOf(error));
      }
      return;
    } finally {
      if (mounted) {
        setState(() => row.isSaving = false);
      }
    }
    // A field that lost focus during the call could not save.
    if (mounted) {
      await _saveEdit(row);
    }
  }

  /// Saves an edit of a set the server has when its field loses focus.
  Future<void> _saveEdit(_Row row) async {
    final id = row.serverId;
    if (id == null || row.isSaving) {
      return;
    }
    final problem = row.validationError;
    if (problem != null) {
      setState(() => row.error = problem);
      return;
    }
    if (row.values == row.saved) {
      if (row.error != null) {
        setState(() => row.error = null);
      }
      return;
    }

    setState(() {
      row.isSaving = true;
      row.error = null;
    });
    final values = row.values;
    try {
      // Only a new weight is questioned, not a change of the reps or the RIR.
      if (values.weightKg != row.saved.weightKg &&
          _isUnusualWeight(row) &&
          !await _confirmWeight(row)) {
        return;
      }
      await widget.actions.update(widget.exercise, id, values);
      row.saved = values;
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => row.error = _messageOf(error));
      }
      return;
    } finally {
      if (mounted) {
        setState(() => row.isSaving = false);
      }
    }
    // The row can change while the call runs, for example when the sides are
    // switched off in a dialog that was already open. That change is saved too.
    if (mounted && row.values != values) {
      await _saveEdit(row);
    }
  }

  void _toggleType(_Row row) {
    setState(
      () => row.type = row.type == SetTypes.warmUp
          ? SetTypes.normal
          : SetTypes.warmUp,
    );
    _saveEdit(row);
  }

  /// Switching on fills both sides from the reps; switching off keeps the
  /// higher side.
  Future<void> _setUnilateral(_Row row, bool value) async {
    if (!value) {
      final confirmed = await confirmUnilateralOff(
        context,
        left: row.repsLeft,
        right: row.repsRight,
      );
      if (!confirmed || !mounted) {
        return;
      }
    }
    setState(() {
      if (value) {
        row
          ..repsLeft = row.reps
          ..repsRight = row.reps
          ..reps = null;
      } else {
        row
          ..reps = higherSide(row.repsLeft, row.repsRight)
          ..repsLeft = null
          ..repsRight = null;
      }
      row
        ..isUnilateral = value
        ..error = null;
    });
    await _saveEdit(row);
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  /// A row the server does not have is dropped at once.
  void _removeDraft(_Row row) => setState(() => _rows.remove(row));

  Future<void> _removeSaved(_Row row) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Ukloniti seriju?',
      message: row.isCompleted
          ? 'Završena serija će biti uklonjena iz treninga.'
          : 'Serija će biti uklonjena iz treninga.',
      confirmLabel: 'Ukloni',
    );
    if (!confirmed || !mounted) {
      return;
    }
    try {
      await widget.actions.remove(widget.exercise, row.serverId!);
      if (mounted) {
        setState(() => _rows.remove(row));
      }
    } on ApiException catch (error) {
      _showMessage(error.message);
    }
  }

  String? get _planSummary {
    final targets = widget.exercise.targets;
    if (targets.isEmpty) {
      return null;
    }
    final parts = [
      for (final target in targets)
        RepsFormat.format(target.targetReps, target.targetRepsMax),
    ];
    return 'Plan: ${parts.join(' · ')} ponavljanja';
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final exercise = widget.exercise;
    var workingNumber = 0;

    return Card(
      margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            widget.dragHandle(_buildHeader(theme)),
            const SizedBox(height: 8),
            const SetTableHeader(columns: _columns),
            const SizedBox(height: 4),
            for (var i = 0; i < _rows.length; i++)
              _buildRow(
                _rows[i],
                i,
                _rows[i].type == SetTypes.warmUp ? 'W' : '${++workingNumber}',
                exercise.targetFor(i),
              ),
            const SizedBox(height: 8),
            Align(
              alignment: Alignment.centerLeft,
              child: TextButton.icon(
                onPressed: _canAddSet ? _addSet : null,
                icon: const Icon(Icons.add),
                label: const Text('Dodaj seriju'),
              ),
            ),
            if (!_canAddSet)
              Text(
                'Vježba može imati najviše '
                '${WorkoutValidators.maxSetsPerExercise} serija.',
                style: theme.textTheme.bodySmall,
              ),
          ],
        ),
      ),
    );
  }

  Widget _buildHeader(ThemeData theme) {
    final exercise = widget.exercise;
    final summary = _planSummary;

    return Row(
      children: [
        ExerciseImage(
          service: widget.exercises,
          imageUrl: exercise.imageUrl,
          size: _thumbnailSize,
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(exercise.exerciseName, style: theme.textTheme.titleMedium),
              Text(exercise.muscleGroupName, style: theme.textTheme.bodySmall),
              if (summary != null)
                Text(summary, style: theme.textTheme.bodySmall),
            ],
          ),
        ),
        PopupMenuButton<_CardAction>(
          tooltip: 'Radnje nad vježbom',
          onSelected: (action) => switch (action) {
            _CardAction.moveUp => widget.onMove(-1),
            _CardAction.moveDown => widget.onMove(1),
            _CardAction.swap => widget.onSwap(),
            _CardAction.remove => widget.onRemove(),
          },
          itemBuilder: (_) => [
            PopupMenuItem(
              value: _CardAction.moveUp,
              enabled: widget.canMoveUp,
              child: Text(
                widget.canMoveUp
                    ? 'Pomjeri gore'
                    : 'Pomjeri gore (već je prva u treningu)',
              ),
            ),
            PopupMenuItem(
              value: _CardAction.moveDown,
              enabled: widget.canMoveDown,
              child: Text(
                widget.canMoveDown
                    ? 'Pomjeri dolje'
                    : 'Pomjeri dolje (već je zadnja u treningu)',
              ),
            ),
            PopupMenuItem(
              value: _CardAction.swap,
              enabled: widget.canSwap,
              child: Text(
                widget.canSwap
                    ? 'Zamijeni vježbu'
                    : 'Zamijeni vježbu (promjena je u toku)',
              ),
            ),
            const PopupMenuItem(
              value: _CardAction.remove,
              child: Text('Ukloni vježbu'),
            ),
          ],
        ),
      ],
    );
  }

  /// The records the server gives the set of a ticked row.
  List<String> _recordsOf(_Row row) => !row.isCompleted
      ? const []
      : widget.exercise.sets
                .where((set) => set.id == row.serverId)
                .firstOrNull
                ?.records ??
            const [];

  Widget _buildRow(_Row row, int index, String label, PlanTarget? target) {
    final records = _recordsOf(row);
    final targetReps = target == null
        ? null
        : RepsFormat.format(target.targetReps, target.targetRepsMax);
    final name = '${index + 1}. serija';
    final hints = row.takesHints ? _previousFor(index) : null;
    final weightHint = hints == null
        ? '0'
        : switch (hints.weightHint) {
            final weight? => WorkoutFormat.weight(weight),
            null => null,
          };

    return SetRow(
      dismissKey: row.key,
      numberLabel: label,
      isWarmUp: row.type == SetTypes.warmUp,
      onToggleType: () => _toggleType(row),
      columns: _columns,
      canRemove: row.serverId == null && !row.isSaving,
      onRemove: () => _removeDraft(row),
      onRemoveBlocked: () {
        if (row.serverId != null && !row.isSaving) {
          _removeSaved(row);
        }
      },
      footer: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisSize: MainAxisSize.min,
        children: [
          Tooltip(
            message: row.isSaving
                ? 'Čuvanje je u toku.'
                : 'Unilateralna serija: ponavljanja za svaku stranu',
            child: FilterChip(
              label: const Text('Unilateralno'),
              materialTapTargetSize: MaterialTapTargetSize.padded,
              selected: row.isUnilateral,
              onSelected: row.isSaving
                  ? null
                  : (value) => _setUnilateral(row, value),
            ),
          ),
          if (records.isNotEmpty) RecordBadge(records: records),
        ],
      ),
      error: row.error,
      cells: [
        WorkoutNumberField(
          initialText: row.weightText,
          isDecimal: true,
          hint: weightHint,
          focusRequest: row.weightFocusRequest,
          semanticLabel: 'Težina u kilogramima, $name',
          hasError:
              row.error != null &&
              WorkoutValidators.weight(row.weightText) != null,
          onChanged: (value) => row.weightText = value,
          onBlur: () => _saveEdit(row),
        ),
        if (row.isUnilateral)
          Row(
            children: [
              Expanded(
                child: WorkoutNumberField(
                  initialText: row.repsLeft?.toString() ?? '',
                  label: 'L',
                  hint: hints?.repsLeftHint?.toString() ?? targetReps,
                  semanticLabel: 'Ponavljanja lijevo, $name',
                  hasError:
                      row.error != null &&
                      WorkoutValidators.repsLeft(row.repsLeft) != null,
                  onChanged: (value) =>
                      row.repsLeft = int.tryParse(value.trim()),
                  onBlur: () => _saveEdit(row),
                ),
              ),
              const SizedBox(width: _sideGap),
              Expanded(
                child: WorkoutNumberField(
                  initialText: row.repsRight?.toString() ?? '',
                  label: 'D',
                  hint: hints?.repsRightHint?.toString() ?? targetReps,
                  semanticLabel: 'Ponavljanja desno, $name',
                  hasError:
                      row.error != null &&
                      WorkoutValidators.repsRight(row.repsRight) != null,
                  onChanged: (value) =>
                      row.repsRight = int.tryParse(value.trim()),
                  onBlur: () => _saveEdit(row),
                ),
              ),
            ],
          )
        else
          WorkoutNumberField(
            initialText: row.reps?.toString() ?? '',
            hint: hints?.repsHint?.toString() ?? targetReps,
            semanticLabel: 'Broj ponavljanja, $name',
            hasError:
                row.error != null && WorkoutValidators.reps(row.reps) != null,
            onChanged: (value) => row.reps = int.tryParse(value.trim()),
            onBlur: () => _saveEdit(row),
          ),
        WorkoutNumberField(
          initialText: row.rir?.toString() ?? '',
          hint: target?.targetRir?.toString(),
          semanticLabel: 'Ponavljanja u rezervi, $name',
          hasError: row.error != null && WorkoutValidators.rir(row.rir) != null,
          onChanged: (value) => row.rir = int.tryParse(value.trim()),
          onBlur: () => _saveEdit(row),
        ),
        Tooltip(
          message: row.isSaving
              ? 'Čuvanje je u toku.'
              : row.isCompleted
              ? 'Poništi završetak serije'
              : 'Označi seriju završenom',
          child: Checkbox(
            value: row.isCompleted,
            onChanged: row.isSaving
                ? null
                : (_) => row.isCompleted ? _uncomplete(row) : _complete(row),
          ),
        ),
      ],
    );
  }
}
