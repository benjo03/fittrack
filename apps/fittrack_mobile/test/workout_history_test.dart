import 'package:fittrack_mobile/screens/workout_details_page.dart';
import 'package:fittrack_mobile/screens/workout_history_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

WorkoutHistoryItem historyItem(int id, String name, {double volume = 1150}) =>
    WorkoutHistoryItem(
      id: id,
      name: name,
      startedAt: DateTime.utc(2026, 12, 20, 17, 0),
      endedAt: DateTime.utc(2026, 12, 20, 18, 5),
      exerciseCount: 3,
      completedSetCount: 9,
      volumeKg: volume,
    );

Future<FakeWorkoutService> pumpHistory(
  WidgetTester tester,
  List<WorkoutHistoryItem> items,
) async {
  tester.view.physicalSize = const Size(800, 2400);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final service = FakeWorkoutService()..historyItems = items;
  await tester.pumpWidget(
    workoutApp(
      WorkoutHistoryPage(service: service, exercises: FakeWorkoutExercises()),
    ),
  );
  await tester.pumpAndSettle();
  return service;
}

Workout finishedWorkout({List<WorkoutExercise>? exercises}) {
  final base = makeWorkout(
    name: 'Noge',
    startedAt: DateTime.utc(2026, 12, 20, 17, 0),
    exercises:
        exercises ??
        [
          workoutExercise(
            1,
            'Čučanj',
            sets: [
              doneSet(11, weight: 100, reps: 5),
              doneSet(12, weight: 60, reps: 10),
            ],
          ),
        ],
  );
  return Workout(
    id: base.id,
    name: base.name,
    status: WorkoutStatuses.completed,
    startedAt: base.startedAt,
    endedAt: DateTime.utc(2026, 12, 20, 18, 5),
    volumeKg: 1100,
    exercises: base.exercises,
  );
}

Future<FakeWorkoutService> pumpDetails(
  WidgetTester tester,
  Workout workout,
) async {
  tester.view.physicalSize = const Size(800, 2400);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final service = FakeWorkoutService(current: workout);
  await tester.pumpWidget(
    workoutApp(
      WorkoutDetailsPage(
        service: service,
        exercises: FakeWorkoutExercises(),
        id: workout.id,
        title: workout.name,
      ),
    ),
  );
  await tester.pumpAndSettle();
  return service;
}

final confirmPicker = find
    .descendant(
      of: find.byType(DatePickerDialog),
      matching: find.byType(TextButton),
    )
    .last;

void main() {
  group('history list', () {
    testWidgets('shows the workouts with date, duration, counts and volume', (
      tester,
    ) async {
      await pumpHistory(tester, [historyItem(1, 'Noge')]);

      expect(find.text('Noge'), findsOneWidget);
      expect(find.textContaining('1 h 05 min'), findsOneWidget);
      expect(find.textContaining('3 vježbi'), findsOneWidget);
      expect(find.textContaining('9 serija'), findsOneWidget);
      expect(find.textContaining('1.150 kg'), findsOneWidget);
      expect(find.textContaining('20.12.2026.'), findsOneWidget);
    });

    testWidgets('an empty history says so', (tester) async {
      await pumpHistory(tester, const []);

      expect(find.text('Još nemate završenih treninga.'), findsOneWidget);
    });

    testWidgets('"Učitaj još" adds the next page below the first', (
      tester,
    ) async {
      final service = await pumpHistory(tester, [
        for (var i = 1; i <= 12; i++) historyItem(i, 'Trening $i'),
      ]);

      await tester.scrollUntilVisible(find.text('Učitaj još'), 300);
      await tester.tap(find.text('Učitaj još'));
      await tester.pumpAndSettle();
      await tester.scrollUntilVisible(find.text('Trening 12'), 300);

      expect(find.text('Trening 12'), findsOneWidget);
      expect(service.calls.where((call) => call.startsWith('history')), [
        'history 1',
        'history 2',
      ]);
    });

    testWidgets('reset is disabled with a reason while no date is chosen', (
      tester,
    ) async {
      await pumpHistory(tester, [historyItem(1, 'Noge')]);

      final button = tester.widget<TextButton>(
        find.widgetWithText(TextButton, 'Poništi filter'),
      );
      expect(button.onPressed, isNull);
      expect(find.byTooltip('Datumi nisu odabrani.'), findsOneWidget);
    });

    testWidgets('a "Do" date before "Od" shows the message and asks nothing', (
      tester,
    ) async {
      final service = await pumpHistory(tester, [historyItem(1, 'Noge')]);

      // "Od" is today (the picker opens on it), "Do" is the 1st of the month.
      await tester.tap(find.text('Od'));
      await tester.pumpAndSettle();
      await tester.tap(confirmPicker);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Do'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('1').first);
      await tester.tap(confirmPicker);
      await tester.pumpAndSettle();

      expect(find.text(WorkoutHistoryRange.invalidMessage), findsOneWidget);
      expect(service.calls.where((call) => call.startsWith('history')), [
        'history 1',
        'history 1',
      ]);

      // Resetting removes both dates and the list comes back.
      await tester.tap(find.text('Poništi filter'));
      await tester.pumpAndSettle();
      expect(find.text(WorkoutHistoryRange.invalidMessage), findsNothing);
      expect(find.text('Noge'), findsOneWidget);
    }, skip: DateTime.now().day == 1);

    testWidgets('a chosen day is sent as a range of local days', (
      tester,
    ) async {
      final service = await pumpHistory(tester, [historyItem(1, 'Noge')]);

      await tester.tap(find.text('Od'));
      await tester.pumpAndSettle();
      await tester.tap(confirmPicker);
      await tester.pumpAndSettle();

      final range = service.historyRanges.last!;
      final today = DateTime.now();
      expect(range.from, DateTime(today.year, today.month, today.day).toUtc());
      expect(range.to, isNull);
    });
  });

  group('workout details', () {
    testWidgets('shows duration, totals, the exercise and its sets', (
      tester,
    ) async {
      await pumpDetails(tester, finishedWorkout());

      expect(find.textContaining('Trajanje: 1 h 05 min'), findsOneWidget);
      expect(find.textContaining('Volumen: 1.100 kg'), findsOneWidget);
      expect(find.text('Čučanj'), findsOneWidget);
      expect(find.text('100 kg × 5'), findsOneWidget);
      expect(find.text('1. serija'), findsOneWidget);
      expect(find.text('2. serija'), findsOneWidget);
    });

    testWidgets('deleting a set asks first and then removes it', (
      tester,
    ) async {
      final service = await pumpDetails(tester, finishedWorkout());

      await tester.tap(find.byTooltip('Obriši seriju').first);
      await tester.pumpAndSettle();
      expect(find.text('Obrisati seriju?'), findsOneWidget);
      await tester.tap(find.text('Otkaži'));
      await tester.pumpAndSettle();
      expect(service.calls, isNot(contains('removeSet 11')));

      await tester.tap(find.byTooltip('Obriši seriju').first);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Obriši'));
      await tester.pumpAndSettle();

      expect(service.calls, contains('removeSet 11'));
      expect(find.text('100 kg × 5'), findsNothing);
      expect(find.text('Serija je obrisana.'), findsOneWidget);
    });

    testWidgets('the last completed set cannot be deleted and says why', (
      tester,
    ) async {
      await pumpDetails(
        tester,
        finishedWorkout(
          exercises: [
            workoutExercise(1, 'Čučanj', sets: [doneSet(11)]),
          ],
        ),
      );

      final button = tester.widget<IconButton>(
        find.widgetWithIcon(IconButton, Icons.delete),
      );
      expect(button.onPressed, isNull);
      expect(
        find.byTooltip('Trening mora imati bar jednu završenu seriju.'),
        findsOneWidget,
      );
    });

    testWidgets('editing a set validates, saves and refreshes the totals', (
      tester,
    ) async {
      final service = await pumpDetails(tester, finishedWorkout());

      await tester.tap(find.byTooltip('Izmijeni seriju').first);
      await tester.pumpAndSettle();

      // An empty reps field shows the message with the limits under it.
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Ponavljanja'),
        '',
      );
      await tester.tap(find.text('Sačuvaj seriju'));
      await tester.pumpAndSettle();
      expect(find.text(WorkoutValidators.repsMessage), findsOneWidget);
      expect(service.calls, isNot(contains('updateSet 11')));

      await tester.enterText(
        find.widgetWithText(TextFormField, 'Ponavljanja'),
        '6',
      );
      await tester.tap(find.text('Sačuvaj seriju'));
      await tester.pumpAndSettle();

      expect(service.calls, contains('updateSet 11'));
      expect(service.sentSets.last, {
        'type': 'Normal',
        'weight': 100.0,
        'reps': 6,
      });
      expect(find.text('100 kg × 6'), findsOneWidget);
      expect(find.textContaining('Volumen: 1.200 kg'), findsOneWidget);
    });

    testWidgets('turning a set into a warm-up lowers the volume', (
      tester,
    ) async {
      final service = await pumpDetails(tester, finishedWorkout());

      await tester.tap(find.byTooltip('Izmijeni seriju').first);
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(SwitchListTile, 'Zagrijavanje'));
      await tester.tap(find.text('Sačuvaj seriju'));
      await tester.pumpAndSettle();

      expect(service.sentSets.last['type'], 'WarmUp');
      expect(find.text('Zagrijavanje'), findsOneWidget);
      expect(find.textContaining('Volumen: 600 kg'), findsOneWidget);
    });
  });
}
