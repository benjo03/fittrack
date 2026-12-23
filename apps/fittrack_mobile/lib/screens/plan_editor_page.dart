import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/plan_exercise_card.dart';
import '../widgets/plan_item_toolbar.dart';
import '../widgets/tabbed_form_page.dart';
import 'exercise_picker_page.dart';

/// Create or edit one plan with all its workouts, exercises and sets, on two
/// tabs. Closes with the saved plan. The page is only opened when there is a
/// split type to choose.
class PlanEditorPage extends StatefulWidget {
  const PlanEditorPage({
    super.key,
    required this.plans,
    required this.exercises,
    required this.splitTypes,
    required this.muscleGroups,
    this.planId,
  }) : assert(planId != null || plans is CreatingPlanStore);

  /// Trainer plans, the client's own plans or a client's copy of a bought
  /// plan; the editor adapts to the store.
  final PlanStore plans;
  final ExerciseService exercises;
  final List<ReferenceOption> splitTypes;
  final List<ReferenceOption> muscleGroups;

  /// The plan to edit; null creates a new one.
  final int? planId;

  @override
  State<PlanEditorPage> createState() => _PlanEditorPageState();
}

class _PlanEditorPageState extends State<PlanEditorPage>
    with ServerForm, SingleTickerProviderStateMixin {
  static const _sendingReason = 'Snimanje plana je u toku.';
  static const _publishedNotice =
      'Plan je objavljen: izmjene su odmah vidljive njegovim kupcima.';
  static const _clientNotice = 'Izmjene su odmah vidljive klijentu.';
  static const _basicTab = 0;
  static const _workoutsTab = 1;

  /// A client's copy has no basic data to change, so it shows no tabs.
  late final _tabs = TabController(
    length: 2,
    initialIndex: widget.plans.isContentOnly ? _workoutsTab : _basicTab,
    vsync: this,
  );

  PlanDraft? _draft;
  String? _loadError;
  bool _isDirty = false;

  /// Set by the first save attempt; from then on the input is checked as it
  /// changes, and errors show on the tabs.
  bool _attempted = false;

  @override
  void initState() {
    super.initState();
    _tabs.addListener(_onTabChanged);
    if (widget.planId == null) {
      _draft = PlanDraft(isPersonal: widget.plans.isPersonal);
    } else {
      _loadPlan();
    }
  }

  void _onTabChanged() {
    if (mounted) {
      setState(() {});
    }
  }

  @override
  void dispose() {
    _tabs.dispose();
    super.dispose();
  }

  Future<void> _loadPlan() async {
    setState(() => _loadError = null);
    try {
      final plan = await widget.plans.get(widget.planId!);
      if (mounted) {
        setState(() => _draft = plan);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _loadError = error.message);
      }
    }
  }

  void _touch([VoidCallback? change]) {
    setState(() {
      change?.call();
      _isDirty = true;
    });
  }

  /// A typed value changed. The page only rebuilds once errors are showing.
  void _onEdited() {
    if (!_isDirty || _attempted) {
      setState(() => _isDirty = true);
    }
  }

  void _move<T>(List<T> list, int index, int delta) {
    final target = index + delta;
    if (target < 0 || target >= list.length) {
      return;
    }
    _touch(() => list.insert(target, list.removeAt(index)));
  }

  /// The list widget has already corrected [newIndex] for the removed item.
  void _reorder<T>(List<T> list, int oldIndex, int newIndex) {
    _touch(() => list.insert(newIndex, list.removeAt(oldIndex)));
  }

  /// The names the server uses for every field this page shows, in screen order.
  List<String> _shownFields() {
    final draft = _draft!;
    final fields = <String>[
      if (!draft.isContentOnly) ...[
        'name',
        'description',
        'splitTypeId',
        'durationWeeks',
        'price',
      ],
      'workouts',
    ];
    for (var w = 0; w < draft.workouts.length; w++) {
      final workout = draft.workouts[w];
      fields
        ..add('workouts[$w].name')
        ..add('workouts[$w].exercises');
      for (var e = 0; e < workout.exercises.length; e++) {
        final exercise = workout.exercises[e];
        final path = 'workouts[$w].exercises[$e]';
        fields
          ..add('$path.exerciseId')
          ..add('$path.sets');
        for (var s = 0; s < exercise.sets.length; s++) {
          fields
            ..add('$path.sets[$s].targetReps')
            ..add('$path.sets[$s].targetRepsMax')
            ..add('$path.sets[$s].targetRir');
        }
      }
    }
    return fields;
  }

  Map<String, String> get _clientErrors =>
      _attempted ? PlanDraftValidator.validate(_draft!) : const {};

  /// A message of the server comes first, because it is the newer one.
  String? _error(String path) => serverError(path) ?? _clientErrors[path];

  /// Every field with a message, in screen order.
  List<String> get _errorPaths => [
    for (final path in _shownFields())
      if (_error(path) != null) path,
  ];

  int _errorCount(int tab) => _errorPaths
      .where(
        (path) =>
            PlanDraftValidator.isWorkoutPath(path) == (tab == _workoutsTab),
      )
      .length;

  Future<void> _save() async {
    final draft = _draft!;
    setState(() => _attempted = true);
    final errors = PlanDraftValidator.validate(draft);
    if (errors.isNotEmpty) {
      _tabs.animateTo(
        PlanDraftValidator.isWorkoutPath(errors.keys.first)
            ? _workoutsTab
            : _basicTab,
      );
      await WidgetsBinding.instance.endOfFrame;
      if (mounted) {
        _revealFirstInvalidField();
      }
      return;
    }

    await submitForm(_shownFields().toSet(), () async {
      final saved = widget.planId == null
          ? await (widget.plans as CreatingPlanStore).create(draft)
          : await widget.plans.update(widget.planId!, draft);
      if (mounted) {
        Navigator.of(context).pop(saved);
      }
    });
    if (!mounted) {
      return;
    }
    // A message of the server can belong to the other tab.
    final paths = _errorPaths;
    if (paths.isNotEmpty) {
      _tabs.animateTo(
        PlanDraftValidator.isWorkoutPath(paths.first)
            ? _workoutsTab
            : _basicTab,
      );
    }
  }

  void _revealFirstInvalidField() {
    final invalid = formKey.currentState?.validateGranularly();
    if (invalid != null && invalid.isNotEmpty) {
      Scrollable.ensureVisible(
        invalid.first.context,
        duration: const Duration(milliseconds: 200),
        alignment: 0.1,
      );
    }
  }

  Future<Exercise?> _pickExercise() => Navigator.of(context).push<Exercise>(
    MaterialPageRoute(
      builder: (_) => ExercisePickerPage(
        service: widget.exercises,
        muscleGroups: widget.muscleGroups,
      ),
    ),
  );

  Future<void> _addExercise(PlanWorkoutDraft workout) async {
    final picked = await _pickExercise();
    if (picked == null || !mounted) {
      return;
    }
    _touch(
      () => workout.exercises.add(
        PlanExerciseDraft(
          exerciseId: picked.id,
          exerciseName: picked.name,
          muscleGroupName: picked.muscleGroupName,
          imageUrl: picked.imageUrl,
        ),
      ),
    );
  }

  /// The same exercise, or leaving the picker, changes nothing.
  Future<void> _replaceExercise(
    PlanWorkoutDraft workout,
    int index,
    String path,
  ) async {
    final current = workout.exercises[index];
    final picked = await _pickExercise();
    if (picked == null || !mounted || picked.id == current.exerciseId) {
      return;
    }
    clearServerError('$path.exerciseId');
    _touch(() => workout.exercises[index] = current.replacedWith(picked));
  }

  Future<void> _removeWorkout(PlanDraft draft, int index) async {
    final workout = draft.workouts[index];
    final name = workout.name.trim().isEmpty
        ? 'bez naziva'
        : workout.name.trim();
    final confirmed = await showConfirmDialog(
      context,
      title: 'Uklanjanje treninga',
      message: workout.exercises.isEmpty
          ? 'Ukloniti trening „$name”?'
          : 'Ukloniti trening „$name” sa svim vježbama i serijama?',
      confirmLabel: 'Ukloni',
    );
    if (confirmed && mounted) {
      _touch(() => draft.workouts.removeAt(index));
    }
  }

  Future<void> _removeExercise(PlanWorkoutDraft workout, int index) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Uklanjanje vježbe',
      message:
          'Ukloniti vježbu „${workout.exercises[index].exerciseName}” '
          'sa svim serijama?',
      confirmLabel: 'Ukloni',
    );
    if (confirmed && mounted) {
      _touch(() => workout.exercises.removeAt(index));
    }
  }

  /// A set exists only in the unsaved draft, so it is removed at once and the
  /// snackbar offers to bring it back.
  void _removeSet(PlanExerciseDraft exercise, int index) {
    final removed = exercise.sets[index];
    _touch(() => exercise.sets.removeAt(index));
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          content: Text('Serija ${index + 1} je uklonjena.'),
          behavior: SnackBarBehavior.floating,
          action: SnackBarAction(
            label: 'Poništi',
            onPressed: () {
              if (!mounted) {
                return;
              }
              _touch(
                () => exercise.sets.insert(
                  index.clamp(0, exercise.sets.length),
                  removed,
                ),
              );
            },
          ),
        ),
      );
  }

  @override
  Widget build(BuildContext context) {
    final draft = _draft;
    final isNew = widget.planId == null;
    final isPersonal = widget.plans.isPersonal;
    final isContentOnly = widget.plans.isContentOnly;

    return TabbedFormPage(
      title: isContentOnly
          ? 'Izmjena plana klijenta'
          : isPersonal
          ? (isNew ? 'Novi vlastiti plan' : 'Izmjena vlastitog plana')
          : (isNew ? 'Novi plan' : 'Izmjena plana'),
      formKey: formKey,
      blockedReason: isSending ? _sendingReason : null,
      isDirty: _isDirty,
      onChanged: _onEdited,
      tabBar: isContentOnly
          ? null
          : TabBar(
              controller: _tabs,
              tabs: [
                _buildTab('Osnovno', _basicTab),
                _buildTab('Treninzi', _workoutsTab),
              ],
            ),
      body: draft == null
          ? _buildLoading()
          : isContentOnly
          ? _buildWorkoutsTab(draft)
          : IndexedStack(
              index: _tabs.index,
              children: [_buildBasicTab(draft), _buildWorkoutsTab(draft)],
            ),
      bottom: draft == null ? const SizedBox.shrink() : _buildBottom(),
    );
  }

  Widget _buildTab(String label, int tab) {
    final count = _draft == null ? 0 : _errorCount(tab);
    return Tab(
      child: Semantics(
        label: count == 0 ? label : '$label, broj grešaka: $count',
        excludeSemantics: true,
        child: Badge(
          label: Text('$count'),
          isLabelVisible: count > 0,
          offset: const Offset(12, -8),
          child: Text(label),
        ),
      ),
    );
  }

  Widget _buildLoading() {
    final theme = Theme.of(context);
    final error = _loadError;

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        const SizedBox(height: 48),
        if (error == null)
          const Center(child: CircularProgressIndicator())
        else ...[
          Text(
            error,
            style: theme.textTheme.bodyMedium?.copyWith(
              color: theme.colorScheme.error,
            ),
            textAlign: TextAlign.center,
          ),
          const SizedBox(height: 12),
          OutlinedButton(
            onPressed: _loadPlan,
            child: const Text('Pokušaj ponovo'),
          ),
        ],
      ],
    );
  }

  /// What the save bar says: the first message and where it is, so an error on
  /// the other tab or far down the list is never lost.
  Widget _buildBottom() {
    final paths = _errorPaths;
    final first = paths.isEmpty ? null : paths.first;
    final summary = first == null
        ? null
        : [
            PlanDraftValidator.describeLocation(first),
            _error(first)!,
          ].where((part) => part.isNotEmpty).join(': ');

    return SubmitButton(
      label: 'Sačuvaj plan',
      onPressed: _save,
      isSending: isSending,
      sendingReason: _sendingReason,
      error:
          formError ??
          (summary == null ? null : 'Ima grešaka (${paths.length}). $summary'),
    );
  }

  Widget _buildNotice(ThemeData theme, String text) => Card(
    color: theme.colorScheme.secondaryContainer,
    child: ListTile(
      leading: Icon(
        Icons.info_outline,
        color: theme.colorScheme.onSecondaryContainer,
      ),
      title: Text(
        text,
        style: theme.textTheme.bodyMedium?.copyWith(
          color: theme.colorScheme.onSecondaryContainer,
        ),
      ),
    ),
  );

  Widget _buildBasicTab(PlanDraft draft) {
    final theme = Theme.of(context);

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        if (draft.isPublished) ...[
          _buildNotice(theme, _publishedNotice),
          const SizedBox(height: 16),
        ],
        TextFormField(
          initialValue: draft.name,
          decoration: const InputDecoration(
            labelText: 'Naziv plana',
            helperText: '2 do 100 znakova',
          ),
          textCapitalization: TextCapitalization.sentences,
          validator: PlanValidators.name,
          forceErrorText: _error('name'),
          onChanged: (value) {
            draft.name = value;
            _onEdited();
          },
        ),
        const SizedBox(height: 16),
        TextFormField(
          initialValue: draft.description,
          decoration: const InputDecoration(
            labelText: 'Opis (neobavezno)',
            helperText: 'Najviše ${PlanLimits.descriptionMaxLength} znakova',
          ),
          textCapitalization: TextCapitalization.sentences,
          maxLines: 4,
          minLines: 2,
          validator: PlanValidators.description,
          forceErrorText: _error('description'),
          onChanged: (value) {
            draft.description = value;
            _onEdited();
          },
        ),
        const SizedBox(height: 16),
        DropdownButtonFormField<int>(
          initialValue: draft.splitTypeId,
          isExpanded: true,
          decoration: const InputDecoration(labelText: 'Vrsta splita'),
          items: [
            for (final option in widget.splitTypes)
              DropdownMenuItem(value: option.id, child: Text(option.name)),
          ],
          validator: PlanValidators.splitType,
          forceErrorText: _error('splitTypeId'),
          onChanged: (value) {
            draft.splitTypeId = value;
            _onEdited();
          },
        ),
        if (!draft.isPersonal) ...[
          const SizedBox(height: 16),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: PlanNumberField(
                  label: 'Trajanje (sedmice)',
                  initialValue: draft.durationWeeks,
                  helper: '${PlanLimits.minWeeks} do ${PlanLimits.maxWeeks}',
                  validator: PlanValidators.weeks,
                  serverError: _error('durationWeeks'),
                  onChanged: (value) {
                    draft.durationWeeks = value;
                    _onEdited();
                  },
                ),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: TextFormField(
                  initialValue: draft.price == null
                      ? ''
                      : PlanValidators.formatPrice(draft.price!),
                  decoration: const InputDecoration(
                    labelText: 'Cijena',
                    helperText: 'Npr. 9,99',
                    suffixText: PriceFormat.currencyLabel,
                  ),
                  keyboardType: const TextInputType.numberWithOptions(
                    decimal: true,
                  ),
                  validator: PlanValidators.price,
                  forceErrorText: _error('price'),
                  onChanged: (value) {
                    draft.price = PlanValidators.parsePrice(value);
                    _onEdited();
                  },
                ),
              ),
            ],
          ),
        ],
      ],
    );
  }

  Widget _buildWorkoutsTab(PlanDraft draft) {
    final theme = Theme.of(context);

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        if (draft.isContentOnly) ...[
          _buildNotice(theme, '${draft.name}\n$_clientNotice'),
          const SizedBox(height: 16),
        ],
        ReorderableListView(
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          buildDefaultDragHandles: false,
          onReorderItem: (from, to) => _reorder(draft.workouts, from, to),
          children: [
            for (var i = 0; i < draft.workouts.length; i++)
              KeyedSubtree(
                key: ValueKey(draft.workouts[i].key),
                child: _buildWorkout(draft, i),
              ),
          ],
        ),
        if (_error('workouts') case final message?)
          Text(
            message,
            style: theme.textTheme.bodySmall?.copyWith(
              color: theme.colorScheme.error,
            ),
          ),
        const SizedBox(height: 8),
        PlanAddButton(
          label: 'Dodaj trening',
          disabledReason: draft.canAddWorkout ? null : PlanReasons.maxWorkouts,
          onPressed: () => _touch(() => draft.workouts.add(PlanWorkoutDraft())),
        ),
      ],
    );
  }

  Widget _buildWorkout(PlanDraft draft, int index) {
    final theme = Theme.of(context);
    final workout = draft.workouts[index];
    final path = 'workouts[$index]';

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            PlanItemToolbar(
              title: 'Trening ${index + 1}',
              index: index,
              count: draft.workouts.length,
              onMove: (delta) => _move(draft.workouts, index, delta),
              onRemove: () => _removeWorkout(draft, index),
              removeReason: draft.workouts.length == 1
                  ? PlanReasons.lastWorkout
                  : null,
            ),
            TextFormField(
              initialValue: workout.name,
              decoration: const InputDecoration(
                labelText: 'Naziv treninga',
                helperText: '2 do 100 znakova',
              ),
              textCapitalization: TextCapitalization.sentences,
              validator: PlanValidators.workoutName,
              forceErrorText: _error('$path.name'),
              onChanged: (value) {
                workout.name = value;
                _onEdited();
              },
            ),
            const SizedBox(height: 12),
            ReorderableListView(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              buildDefaultDragHandles: false,
              onReorderItem: (from, to) =>
                  _reorder(workout.exercises, from, to),
              children: [
                for (var e = 0; e < workout.exercises.length; e++)
                  KeyedSubtree(
                    key: ValueKey(workout.exercises[e].key),
                    child: PlanExerciseCard(
                      exercise: workout.exercises[e],
                      index: e,
                      count: workout.exercises.length,
                      path: '$path.exercises[$e]',
                      exercises: widget.exercises,
                      errorOf: _error,
                      onMove: (delta) => _move(workout.exercises, e, delta),
                      onReplace: () =>
                          _replaceExercise(workout, e, '$path.exercises[$e]'),
                      onRemove: () => _removeExercise(workout, e),
                      onUnilateralChanged: (value) => _touch(
                        () => workout.exercises[e].setAllUnilateral(value),
                      ),
                      onAddSet: () => _touch(() {
                        final sets = workout.exercises[e].sets;
                        sets.add(sets.last.copyAsNew());
                      }),
                      onRemoveSet: (s) => _removeSet(workout.exercises[e], s),
                      onMoveSet: (s, delta) =>
                          _move(workout.exercises[e].sets, s, delta),
                      onReorderSets: (from, to) =>
                          _reorder(workout.exercises[e].sets, from, to),
                      onToggleSetType: (s) => _touch(() {
                        final set = workout.exercises[e].sets[s];
                        set.setType = set.isWarmUp
                            ? SetTypes.normal
                            : SetTypes.warmUp;
                      }),
                      onSetEdited: _onEdited,
                    ),
                  ),
              ],
            ),
            if (_error('$path.exercises') case final message?)
              Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: Text(
                  message,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.error,
                  ),
                ),
              ),
            PlanAddButton(
              label: 'Dodaj vježbu',
              fullWidth: true,
              disabledReason:
                  workout.exercises.length >= PlanLimits.maxExercisesPerWorkout
                  ? PlanReasons.maxExercises
                  : null,
              onPressed: () => _addExercise(workout),
            ),
          ],
        ),
      ),
    );
  }
}
