import 'package:fittrack_mobile/screens/workout_details_page.dart';
import 'package:fittrack_mobile/screens/workout_finish_page.dart';
import 'package:fittrack_mobile/workout/active_workout_controller.dart';
import 'package:fittrack_mobile/workout/open_active_workout.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

WorkoutSet _set(
  int id,
  double weight,
  int minute, [
  List<String> records = const [],
]) => WorkoutSet(
  id: id,
  order: id,
  setType: SetTypes.normal,
  weightKg: weight,
  reps: 8,
  rir: null,
  completedAt: DateTime.utc(2026, 12, 24, 10, minute),
  records: records,
);

/// Two sets of which the second beats the first one.
Workout _withRecords() => makeWorkout(
  exercises: [
    workoutExercise(
      1,
      'Čučanj',
      sets: [
        _set(1, 70, 1, const [RecordTypes.weight]),
        _set(2, 80, 2, const [RecordTypes.weight, RecordTypes.volume]),
      ],
    ),
  ],
);

Future<(FakeWorkoutService, ActiveWorkoutController)> _open(
  WidgetTester tester,
  Workout workout,
) async {
  tester.view.physicalSize = const Size(800, 2400);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final service = FakeWorkoutService(current: workout);
  final controller = ActiveWorkoutController(service)..replace(workout);
  addTearDown(controller.dispose);
  await tester.pumpWidget(
    workoutApp(
      Builder(
        builder: (context) => Scaffold(
          body: FilledButton(
            onPressed: () => showActiveWorkout(
              context,
              workout,
              controller: controller,
              exercises: FakeWorkoutExercises(),
              muscleGroups: FakeOptions(),
              equipmentTypes: FakeOptions(),
            ),
            child: const Text('otvori'),
          ),
        ),
      ),
    ),
  );
  await tester.tap(find.text('otvori'));
  await tester.pumpAndSettle();
  return (service, controller);
}

Future<void> _finish(WidgetTester tester) async {
  await tester.tap(find.widgetWithText(FilledButton, 'Završi'));
  await tester.pumpAndSettle();
  await tester.tap(find.widgetWithText(FilledButton, 'Završi').last);
  await tester.pumpAndSettle();
}

void main() {
  test('a set reads its records from the server', () {
    final set = WorkoutSet.fromJson({
      'id': 1,
      'order': 0,
      'setType': 'Normal',
      'weightKg': 60,
      'records': ['Weight', 'Volume'],
    });

    expect(set.records, [RecordTypes.weight, RecordTypes.volume]);
    expect(
      RecordTypes.label(set.records),
      'Novi rekord: najveća težina, najbolji volumen',
    );
  });

  test('an exercise that is twice in the workout is listed once', () {
    WorkoutExercise entry(int id, List<WorkoutSet> sets) => WorkoutExercise(
      id: id,
      exerciseId: 9,
      exerciseName: 'Čučanj',
      muscleGroupName: 'Noge',
      imageUrl: null,
      order: id,
      sets: sets,
      targets: const [],
    );

    final records = makeWorkout(
      exercises: [
        entry(1, [
          _set(1, 70, 1, const [RecordTypes.weight]),
        ]),
        entry(2, [
          _set(2, 80, 2, const [RecordTypes.weight]),
        ]),
      ],
    ).finalRecords;

    expect(records.single.set.weightKg, 80);
  });

  testWidgets('a trophy appears on a ticked set and goes with the untick', (
    tester,
  ) async {
    final (service, _) = await _open(
      tester,
      makeWorkout(
        exercises: [
          workoutExercise(
            1,
            'Čučanj',
            sets: const [
              WorkoutSet(
                id: 1,
                order: 0,
                setType: SetTypes.normal,
                weightKg: 60,
                reps: 8,
                rir: null,
                completedAt: null,
              ),
            ],
          ),
        ],
      ),
    );
    service.recordsOnComplete = const [RecordTypes.reps];
    const label = 'Novi rekord: najviše ponavljanja';
    expect(find.text(label), findsNothing);

    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();
    expect(find.text(label), findsOneWidget);

    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();
    expect(find.text(label), findsNothing);
  });

  testWidgets('the finish screen lists only the best set of each record, and '
      'the workout is already gone below it', (tester) async {
    final (_, controller) = await _open(tester, _withRecords());
    var shown = 0;
    controller.recordsShown.addListener(() => shown++);

    await _finish(tester);

    expect(find.byType(WorkoutFinishPage), findsOneWidget);
    expect(find.text('Čučanj'), findsNWidgets(2));
    expect(find.byType(ExerciseImage), findsNWidgets(2));
    expect(find.text('Najveća težina: 80 kg × 8'), findsOneWidget);
    expect(find.text('Najbolji volumen: 80 kg × 8'), findsOneWidget);
    expect(find.textContaining('70 kg'), findsNothing);
    expect(shown, 1);
    expect(controller.active, isNull);

    await tester.tap(find.byTooltip('Nazad'));
    await tester.pumpAndSettle();
    expect(find.text('otvori'), findsOneWidget);
  });

  testWidgets('X on the finish screen closes it', (tester) async {
    await _open(tester, _withRecords());
    await _finish(tester);

    await tester.tap(find.byTooltip('Zatvori'));
    await tester.pumpAndSettle();

    expect(find.byType(WorkoutFinishPage), findsNothing);
    expect(find.text('otvori'), findsOneWidget);
  });

  testWidgets('without a record the finish stays a message', (tester) async {
    await _open(
      tester,
      makeWorkout(
        exercises: [
          workoutExercise(1, 'Čučanj', sets: [doneSet(1)]),
        ],
      ),
    );

    await _finish(tester);

    expect(find.byType(WorkoutFinishPage), findsNothing);
    expect(
      find.text('Trening je završen. Završenih serija: 1.'),
      findsOneWidget,
    );
  });

  testWidgets('the routine question comes before the finish screen', (
    tester,
  ) async {
    final workout = makeWorkout(
      exercises: _withRecords().exercises,
      routineUpdateOptions: const [
        RoutineUpdateOption(
          planExerciseName: 'Iskorak',
          workoutExerciseName: 'Čučanj',
        ),
      ],
    );
    await _open(tester, workout);

    await _finish(tester);
    expect(find.text('Ažurirati rutinu?'), findsOneWidget);
    expect(find.byType(WorkoutFinishPage), findsNothing);

    await tester.tap(find.text('Ažuriraj rutinu'));
    await tester.pumpAndSettle();
    expect(find.byType(WorkoutFinishPage), findsOneWidget);
    expect(find.textContaining('Rutina je ažurirana.'), findsOneWidget);
  });

  testWidgets('history details show the trophies of the sets', (tester) async {
    await tester.pumpWidget(
      workoutApp(
        WorkoutDetailsPage(
          service: FakeWorkoutService(current: _withRecords()),
          exercises: FakeWorkoutExercises(),
          id: 5,
          title: 'Noge',
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Novi rekord: najveća težina'), findsOneWidget);
    expect(
      find.text('Novi rekord: najveća težina, najbolji volumen'),
      findsOneWidget,
    );
  });
}
