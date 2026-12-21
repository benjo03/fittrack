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
}) => WorkoutExercise(
  id: id,
  exerciseId: id + 100,
  exerciseName: name,
  muscleGroupName: 'Noge',
  imageUrl: null,
  order: id,
  sets: sets,
  targets: targets,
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
  final calls = <String>[];
  final sentSets = <Map<String, Object?>>[];
  ApiException? failure;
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
            if (s.isCompleted && !s.isWarmUp) s.weightKg * (s.reps ?? 0),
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
      workoutExercise(exerciseId, 'Nova vježba $exerciseId'),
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
  }) async {
    _record('addSet $workoutExerciseId');
    sentSets.add({'type': setType, 'weight': weightKg, 'reps': reps});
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
  }) async {
    _record('updateSet $setId');
    sentSets.add({'type': setType, 'weight': weightKg, 'reps': reps});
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
                  completedAt: s.completedAt,
                )
              : s,
      ],
    );
  }

  @override
  Future<Workout> completeSet(int id, int workoutExerciseId, int setId) async {
    _record('completeSet $setId');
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
                  completedAt: DateTime.now().toUtc(),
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
              )
            : e,
    ]);
  }

  @override
  Future<Workout> finish(int id, {bool updateRoutine = false}) async {
    _record(updateRoutine ? 'finish routine' : 'finish');
    final done = current!;
    current = null;
    return done;
  }

  @override
  Future<Workout> discard(int id) async {
    _record('discard');
    final done = current!;
    current = null;
    return done;
  }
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
