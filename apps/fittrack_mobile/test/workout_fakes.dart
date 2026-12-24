import 'dart:async';
import 'dart:typed_data';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

final workoutClient = ApiClient(baseUrl: 'http://api.test');

Exercise catalogExercise(int id, String name) => Exercise(
  id: id,
  name: name,
  muscleGroupId: 1,
  muscleGroupName: 'Noge',
  equipmentTypeId: 1,
  equipmentTypeName: 'Šipka',
  description: null,
  imageUrl: null,
  isCustom: false,
  canEdit: false,
  planUsageCount: 0,
);

WorkoutExercise workoutExercise(
  int id,
  String name, {
  List<WorkoutSet> sets = const [],
  List<PlanTarget> targets = const [],
  PreviousPerformance? previous,
}) => WorkoutExercise(
  id: id,
  exerciseId: id + 100,
  exerciseName: name,
  muscleGroupName: 'Noge',
  imageUrl: null,
  order: id,
  sets: sets,
  targets: targets,
  previous: previous,
);

WorkoutSet doneSet(int id, {double weight = 60, int reps = 8}) => WorkoutSet(
  id: id,
  order: 0,
  setType: SetTypes.normal,
  weightKg: weight,
  reps: reps,
  rir: null,
  completedAt: DateTime.utc(2026, 12, 21, 10, 5),
);

Workout makeWorkout({
  List<WorkoutExercise>? exercises,
  DateTime? startedAt,
  String name = 'Noge',
  List<RoutineUpdateOption> routineUpdateOptions = const [],
}) => Workout(
  id: 5,
  name: name,
  status: WorkoutStatuses.inProgress,
  startedAt: startedAt ?? DateTime.now().toUtc(),
  endedAt: null,
  volumeKg: 0,
  exercises: exercises ?? [workoutExercise(1, 'Čučanj')],
  routineUpdateOptions: routineUpdateOptions,
);

/// Keeps the workout in memory, like the API does, and records the calls.
class FakeWorkoutService extends WorkoutService {
  FakeWorkoutService({this.current}) : super(workoutClient);

  Workout? current;

  /// What the server knows from last time, by exercise id, for an exercise
  /// that is added or swapped in.
  final previousByExercise = <int, PreviousPerformance>{};
  final calls = <String>[];
  final sentSets = <Map<String, Object?>>[];
  ApiException? failure;

  /// The records the server gives a set when it is completed.
  List<String> recordsOnComplete = const [];

  /// Holds the answer of `updateSet` back until it completes.
  Completer<void>? updateGate;
  int _nextSetId = 100;

  void _record(String call) {
    calls.add(call);
    final error = failure;
    if (error != null) {
      failure = null;
      throw error;
    }
  }

  Workout _replaceExercises(List<WorkoutExercise> exercises) {
    final old = current!;
    return current = Workout(
      id: old.id,
      name: old.name,
      status: old.status,
      startedAt: old.startedAt,
      endedAt: old.endedAt,
      volumeKg: [
        for (final e in exercises)
          for (final s in e.sets)
            if (s.isCompleted && !s.isWarmUp)
              s.weightKg *
                  (s.isUnilateral
                      ? (s.repsLeft ?? 0) + (s.repsRight ?? 0)
                      : s.reps ?? 0),
      ].fold(0, (sum, value) => sum + value),
      exercises: exercises,
      routineUpdateOptions: old.routineUpdateOptions,
    );
  }

  WorkoutExercise _copy(WorkoutExercise e, List<WorkoutSet> sets) =>
      WorkoutExercise(
        id: e.id,
        exerciseId: e.exerciseId,
        exerciseName: e.exerciseName,
        muscleGroupName: e.muscleGroupName,
        imageUrl: e.imageUrl,
        order: e.order,
        sets: sets,
        targets: e.targets,
        previous: e.previous,
      );

  Workout _changeSets(
    int exerciseId,
    List<WorkoutSet> Function(List<WorkoutSet> sets) change,
  ) => _replaceExercises([
    for (final e in current!.exercises)
      e.id == exerciseId ? _copy(e, change(e.sets)) : e,
  ]);

  /// The history items the fake returns, and the ranges asked for.
  List<WorkoutHistoryItem> historyItems = const [];
  final historyRanges = <WorkoutHistoryRange?>[];

  @override
  Future<PagedResult<WorkoutHistoryItem>> history({
    required int page,
    required int pageSize,
    WorkoutHistoryRange? range,
  }) async {
    _record('history $page');
    historyRanges.add(range);
    final start = (page - 1) * pageSize;
    return PagedResult(
      items: historyItems.skip(start).take(pageSize).toList(),
      page: page,
      pageSize: pageSize,
      totalCount: historyItems.length,
      totalPages: (historyItems.length / pageSize).ceil(),
    );
  }

  @override
  Future<Workout> get(int id) async {
    _record('get $id');
    return current!;
  }

  @override
  Future<Workout?> active() async {
    _record('active');
    return current;
  }

  @override
  Future<Workout> start({int? planWorkoutId, String? name}) async {
    _record('start $planWorkoutId');
    return current = makeWorkout(exercises: const []);
  }

  @override
  Future<Workout> addExercise(int id, int exerciseId) async {
    _record('addExercise $exerciseId');
    return _replaceExercises([
      ...current!.exercises,
      workoutExercise(
        exerciseId,
        'Nova vježba $exerciseId',
        previous: previousByExercise[exerciseId],
      ),
    ]);
  }

  @override
  Future<Workout> removeExercise(int id, int workoutExerciseId) async {
    _record('removeExercise $workoutExerciseId');
    return _replaceExercises([
      for (final e in current!.exercises)
        if (e.id != workoutExerciseId) e,
    ]);
  }

  @override
  Future<Workout> reorder(int id, List<int> workoutExerciseIds) async {
    _record('reorder ${workoutExerciseIds.join(',')}');
    final byId = {for (final e in current!.exercises) e.id: e};
    return _replaceExercises([for (final i in workoutExerciseIds) byId[i]!]);
  }

  @override
  Future<Workout> addSet(
    int id,
    int workoutExerciseId, {
    required String setType,
    required double weightKg,
    required int? reps,
    required int? rir,
    bool isUnilateral = false,
    int? repsLeft,
    int? repsRight,
  }) async {
    _record('addSet $workoutExerciseId');
    sentSets.add({
      'type': setType,
      'weight': weightKg,
      'reps': reps,
      if (isUnilateral) 'sides': (repsLeft, repsRight),
    });
    return _changeSets(
      workoutExerciseId,
      (sets) => [
        ...sets,
        WorkoutSet(
          id: _nextSetId++,
          order: sets.length,
          setType: setType,
          weightKg: weightKg,
          reps: reps,
          rir: rir,
          isUnilateral: isUnilateral,
          repsLeft: repsLeft,
          repsRight: repsRight,
          completedAt: null,
        ),
      ],
    );
  }

  @override
  Future<Workout> updateSet(
    int id,
    int workoutExerciseId,
    int setId, {
    required String setType,
    required double weightKg,
    required int? reps,
    required int? rir,
    bool isUnilateral = false,
    int? repsLeft,
    int? repsRight,
  }) async {
    _record('updateSet $setId');
    await updateGate?.future;
    sentSets.add({
      'type': setType,
      'weight': weightKg,
      'reps': reps,
      if (isUnilateral) 'sides': (repsLeft, repsRight),
    });
    return _changeSets(
      workoutExerciseId,
      (sets) => [
        for (final s in sets)
          s.id == setId
              ? WorkoutSet(
                  id: s.id,
                  order: s.order,
                  setType: setType,
                  weightKg: weightKg,
                  reps: reps,
                  rir: rir,
                  isUnilateral: isUnilateral,
                  repsLeft: repsLeft,
                  repsRight: repsRight,
                  completedAt: s.completedAt,
                )
              : s,
      ],
    );
  }

  @override
  Future<Workout> completeSet(int id, int workoutExerciseId, int setId) async {
    _record('completeSet $setId');
    return _setCompletion(workoutExerciseId, setId, DateTime.now().toUtc());
  }

  @override
  Future<Workout> uncompleteSet(
    int id,
    int workoutExerciseId,
    int setId,
  ) async {
    _record('uncompleteSet $setId');
    return _setCompletion(workoutExerciseId, setId, null);
  }

  Workout _setCompletion(
    int workoutExerciseId,
    int setId,
    DateTime? completedAt,
  ) {
    return _changeSets(
      workoutExerciseId,
      (sets) => [
        for (final s in sets)
          s.id == setId
              ? WorkoutSet(
                  id: s.id,
                  order: s.order,
                  setType: s.setType,
                  weightKg: s.weightKg,
                  reps: s.reps,
                  rir: s.rir,
                  isUnilateral: s.isUnilateral,
                  repsLeft: s.repsLeft,
                  repsRight: s.repsRight,
                  completedAt: completedAt,
                  records: completedAt == null ? const [] : recordsOnComplete,
                )
              : s,
      ],
    );
  }

  @override
  Future<Workout> removeSet(int id, int workoutExerciseId, int setId) async {
    _record('removeSet $setId');
    return _changeSets(
      workoutExerciseId,
      (sets) => [
        for (final s in sets)
          if (s.id != setId) s,
      ],
    );
  }

  @override
  Future<Workout> swapExercise(
    int id,
    int workoutExerciseId,
    int exerciseId,
  ) async {
    _record('swapExercise $workoutExerciseId $exerciseId');
    return _replaceExercises([
      for (final e in current!.exercises)
        e.id == workoutExerciseId
            ? WorkoutExercise(
                id: e.id,
                exerciseId: exerciseId,
                exerciseName: 'Zamjena $exerciseId',
                muscleGroupName: e.muscleGroupName,
                imageUrl: null,
                order: e.order,
                sets: const [],
                targets: const [],
                previous: previousByExercise[exerciseId],
              )
            : e,
    ]);
  }

  @override
  Future<Workout> finish(
    int id, {
    bool updateRoutine = false,
    String endMode = WorkoutEndModes.now,
    DateTime? endedAt,
  }) async {
    _record(updateRoutine ? 'finish routine' : 'finish');
    finished.add((endMode: endMode, endedAt: endedAt));
    final done = current!;
    current = null;
    return done;
  }

  final finished = <({String endMode, DateTime? endedAt})>[];
  final endTimes = <DateTime>[];

  @override
  Future<Workout> updateEndTime(int id, DateTime endedAt) async {
    _record('updateEndTime');
    endTimes.add(endedAt);
    return current!;
  }

  @override
  Future<Workout> discard(int id) async {
    _record('discard');
    final done = current!;
    current = null;
    return done;
  }
}

class MemoryRestTimerPreference implements RestTimerPreference {
  MemoryRestTimerPreference({
    this.isEnabled = false,
    this.seconds = RestTimerPreference.defaultSeconds,
  });

  bool isEnabled;
  int seconds;
  bool failsToRead = false;
  bool failsToWrite = false;

  static const _failure = RestTimerPreferenceException(
    FormatException('broken'),
  );

  @override
  Future<RestTimerSettings> read() async =>
      failsToRead ? throw _failure : (isEnabled: isEnabled, seconds: seconds);

  @override
  Future<void> writeEnabled(bool value) async =>
      failsToWrite ? throw _failure : isEnabled = value;

  @override
  Future<void> writeSeconds(int value) async =>
      failsToWrite ? throw _failure : seconds = value;
}

class FakeWorkoutExercises extends ExerciseService {
  FakeWorkoutExercises() : super(workoutClient);

  @override
  Future<PagedResult<Exercise>> list({
    required int page,
    required int pageSize,
    ExerciseFilter filter = const ExerciseFilter(),
  }) async => PagedResult(
    items: [catalogExercise(5, 'Zgibovi')],
    page: page,
    pageSize: pageSize,
    totalCount: 1,
    totalPages: 1,
  );

  ApiException? createFailure;
  final created = <String>[];

  @override
  Future<Exercise> createCustom({
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async {
    final failure = createFailure;
    if (failure != null) {
      throw failure;
    }
    created.add(name);
    return catalogExercise(77, name);
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

class FakeOptions extends ReferenceDataService {
  FakeOptions() : super(workoutClient, '/x');

  @override
  Future<List<ReferenceOption>> listAll() async => const [
    ReferenceOption(id: 1, name: 'Noge'),
    ReferenceOption(id: 2, name: 'Leđa'),
  ];
}

class FakeBoughtPlans extends ClientPlanService {
  FakeBoughtPlans({this.plans = const [], this.workouts = const []})
    : super(workoutClient);

  final List<ClientPlanListItem> plans;
  final List<ClientPlanWorkout> workouts;

  @override
  Future<PagedResult<ClientPlanListItem>> listMine({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async => PagedResult(
    items: plans,
    page: page,
    pageSize: pageSize,
    totalCount: plans.length,
    totalPages: 1,
  );

  @override
  Future<ClientPlanDetails> details(int id) async => ClientPlanDetails(
    item: plans.first,
    history: const [],
    workouts: workouts,
  );
}

class FakeOwnPlans extends PersonalPlanService {
  FakeOwnPlans({this.plans = const []}) : super(workoutClient);

  final List<PersonalPlanListItem> plans;

  @override
  Future<PagedResult<PersonalPlanListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async => PagedResult(
    items: plans,
    page: page,
    pageSize: pageSize,
    totalCount: plans.length,
    totalPages: 1,
  );

  @override
  Future<PlanDraft> get(int id) async => PlanDraft(
    id: id,
    name: 'Vlastiti',
    isPersonal: true,
    workouts: [
      PlanWorkoutDraft(
        id: 31,
        name: 'Gornji dio',
        exercises: [
          PlanExerciseDraft(
            exerciseId: 1,
            exerciseName: 'Zgibovi',
            muscleGroupName: 'Leđa',
            imageUrl: null,
          ),
        ],
      ),
    ],
  );
}

Widget workoutApp(Widget home) => MaterialApp(
  theme: AppTheme.dark(),
  locale: AppLocalization.locale,
  supportedLocales: AppLocalization.supportedLocales,
  localizationsDelegates: AppLocalization.delegates,
  home: home,
);

class FakeHealthService extends HealthService {
  FakeHealthService({List<HealthLogEntry>? entries, this.goal})
    : entries = entries ?? [],
      super(workoutClient);

  final List<HealthLogEntry> entries;
  Goal? goal;
  final storedGoals = <Goal>[];
  ApiException? failure;
  final calls = <String>[];
  int _nextId = 100;

  void _failIfAsked() {
    final error = failure;
    if (error != null) {
      failure = null;
      throw error;
    }
  }

  @override
  Future<PagedResult<HealthLogEntry>> list({
    required int page,
    required int pageSize,
    DateTime? from,
    DateTime? to,
  }) async {
    calls.add('list');
    _failIfAsked();
    final sorted = [...entries]..sort((a, b) => b.date.compareTo(a.date));
    final items = sorted
        .where(
          (entry) =>
              (from == null || !entry.date.isBefore(from)) &&
              (to == null || !entry.date.isAfter(to)),
        )
        .toList();
    return PagedResult(
      items: items.skip((page - 1) * pageSize).take(pageSize).toList(),
      page: page,
      pageSize: pageSize,
      totalCount: items.length,
      totalPages: (items.length / pageSize).ceil(),
    );
  }

  @override
  Future<HealthLogEntry> create({
    required DateTime date,
    required double weightKg,
    required int caloriesKcal,
  }) async {
    calls.add('create');
    _failIfAsked();
    final entry = HealthLogEntry(
      id: _nextId++,
      date: date,
      weightKg: weightKg,
      caloriesKcal: caloriesKcal,
    );
    entries.add(entry);
    return entry;
  }

  @override
  Future<HealthLogEntry> update(
    int id, {
    required DateTime date,
    required double weightKg,
    required int caloriesKcal,
  }) async {
    calls.add('update $id');
    _failIfAsked();
    entries.removeWhere((entry) => entry.id == id);
    final entry = HealthLogEntry(
      id: id,
      date: date,
      weightKg: weightKg,
      caloriesKcal: caloriesKcal,
    );
    entries.add(entry);
    return entry;
  }

  @override
  Future<void> delete(int id) async {
    calls.add('delete $id');
    _failIfAsked();
    entries.removeWhere((entry) => entry.id == id);
  }

  @override
  Future<Goal?> currentGoal() async {
    _failIfAsked();
    return goal;
  }

  @override
  Future<PagedResult<Goal>> goalHistory({
    required int page,
    required int pageSize,
  }) async => PagedResult(
    items: storedGoals,
    page: 1,
    pageSize: pageSize,
    totalCount: storedGoals.length,
    totalPages: 1,
  );

  @override
  Future<Goal> setGoal(
    String goalType, {
    double? targetWeightKg,
    DateTime? targetDate,
  }) async {
    calls.add(
      targetWeightKg == null
          ? 'goal $goalType'
          : 'goal $goalType $targetWeightKg ${formatApiDate(targetDate!)}',
    );
    _failIfAsked();
    final next = Goal(
      goalType: goalType,
      isCurrent: true,
      createdAt: DateTime.utc(2026, 12, 21, 10),
      targetWeightKg: targetWeightKg,
      targetDate: targetDate,
    );
    goal = next;
    final earlier = [
      for (final old in storedGoals)
        Goal(
          goalType: old.goalType,
          isCurrent: false,
          createdAt: old.createdAt,
          targetWeightKg: old.targetWeightKg,
          targetDate: old.targetDate,
        ),
    ];
    storedGoals
      ..clear()
      ..add(next)
      ..addAll(earlier);
    return next;
  }
}

class FakeRecommendationService extends RecommendationService {
  FakeRecommendationService({
    this.result = const Recommendation(status: RecommendationStatuses.noWeight),
  }) : super(workoutClient);

  Recommendation result;
  ApiException? failure;
  int calls = 0;

  @override
  Future<Recommendation> current() async {
    calls++;
    final error = failure;
    if (error != null) {
      throw error;
    }
    return result;
  }
}
