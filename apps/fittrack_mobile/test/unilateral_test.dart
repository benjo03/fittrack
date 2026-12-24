import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';
import 'workout_history_test.dart' show finishedWorkout, pumpDetails;
import 'workout_test.dart' show ActiveHost, pumpActive, type;

const dialogTitle = 'Isključiti unilateralnu seriju?';

Finder get toggle => find.widgetWithText(FilterChip, 'Unilateralno');

/// The text of the set fields in order: weight, the reps (one field or left
/// and right) and RIR, row after row.
List<String> fieldTexts(WidgetTester tester) => [
  for (final field in tester.widgetList<TextField>(find.byType(TextField)))
    field.controller!.text,
];

Future<void> tapToggle(WidgetTester tester, [int row = 0]) async {
  await tester.tap(toggle.at(row));
  await tester.pumpAndSettle();
}

/// An active workout whose only set is completed and unilateral.
Future<ActiveHost> pumpCompletedSides(
  WidgetTester tester,
  int left,
  int right,
) => pumpActive(
  tester,
  workout: makeWorkout(
    exercises: [
      workoutExercise(
        1,
        'Veslanje',
        sets: [
          WorkoutSet(
            id: 11,
            order: 0,
            setType: SetTypes.normal,
            weightKg: 20,
            reps: null,
            isUnilateral: true,
            repsLeft: left,
            repsRight: right,
            rir: null,
            completedAt: DateTime.utc(2026, 12, 21, 10, 5),
          ),
        ],
      ),
    ],
  ),
);

void main() {
  group('active workout', () {
    testWidgets('switching on fills both sides from the reps', (tester) async {
      await pumpActive(tester);
      await type(tester, find.byType(TextField).at(1), '8');

      await tapToggle(tester);

      expect(fieldTexts(tester), ['', '8', '8', '']);
      expect(tester.widget<FilterChip>(toggle).selected, isTrue);
    });

    testWidgets('the switch is at least 40 px high', (tester) async {
      await pumpActive(tester);

      expect(tester.getSize(toggle).height, greaterThanOrEqualTo(40));
    });

    testWidgets('both side fields fit on a narrow phone', (tester) async {
      await pumpCompletedSides(tester, 100, 100);

      tester.view.physicalSize = const Size(360, 800);
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(find.byType(TextField), findsNWidgets(4));
    });

    testWidgets('equal or empty sides switch off without a question', (
      tester,
    ) async {
      await pumpActive(tester);

      await tapToggle(tester);
      await tapToggle(tester);
      expect(find.text(dialogTitle), findsNothing);
      expect(tester.widget<FilterChip>(toggle).selected, isFalse);

      await type(tester, find.byType(TextField).at(1), '8');
      await tapToggle(tester);
      await tapToggle(tester);
      expect(find.text(dialogTitle), findsNothing);
      expect(fieldTexts(tester), ['', '8', '']);

      await tapToggle(tester);
      await type(tester, find.byType(TextField).at(2), '');
      await tapToggle(tester);
      expect(find.text(dialogTitle), findsNothing);
      expect(fieldTexts(tester), ['', '8', '']);
    });

    testWidgets('differing sides ask first; cancelling keeps them and '
        'confirming keeps the higher one', (tester) async {
      final host = await pumpCompletedSides(tester, 7, 8);

      await tapToggle(tester);
      expect(find.text(dialogTitle), findsOneWidget);
      expect(
        find.text('Ostat će veća vrijednost: 8 ponavljanja.'),
        findsOneWidget,
      );
      await tester.tap(find.text('Otkaži'));
      await tester.pumpAndSettle();
      expect(fieldTexts(tester), ['20', '7', '8', '']);
      expect(host.service.calls, isNot(contains('updateSet 11')));

      await tapToggle(tester);
      await tester.tap(find.text('Isključi'));
      await tester.pumpAndSettle();

      expect(fieldTexts(tester), ['20', '8', '']);
      expect(host.service.sentSets.single['reps'], 8);
      expect(host.service.sentSets.single.containsKey('sides'), isFalse);
    });

    testWidgets('switching off while an edit is still saving saves both '
        'changes', (tester) async {
      final host = await pumpCompletedSides(tester, 7, 8);
      final gate = host.service.updateGate = Completer<void>();
      await type(tester, find.byType(TextField).at(1), '9');

      // The dialog takes the focus, so the typed side is saved and still waits.
      await tapToggle(tester);
      await tester.tap(find.text('Isključi'));
      await tester.pumpAndSettle();
      expect(host.service.calls.where((call) => call == 'updateSet 11'), [
        'updateSet 11',
      ]);
      gate.complete();
      await tester.pumpAndSettle();

      expect(host.service.sentSets, hasLength(2));
      expect(host.service.sentSets.last['reps'], 9);
      expect(host.service.sentSets.last.containsKey('sides'), isFalse);
    });

    testWidgets('a completed set switched on is saved with both sides', (
      tester,
    ) async {
      final host = await pumpActive(tester);
      await type(tester, find.byType(TextField).at(1), '8');
      await tester.tap(find.byType(Checkbox));
      await tester.pumpAndSettle();

      await tapToggle(tester);

      expect(host.service.sentSets.last['reps'], isNull);
      expect(host.service.sentSets.last['sides'], (8, 8));
    });

    testWidgets('a missing side shows its message and sends nothing', (
      tester,
    ) async {
      final host = await pumpActive(tester);
      await tapToggle(tester);
      await type(tester, find.byType(TextField).at(1), '8');

      await tester.tap(find.byType(Checkbox));
      await tester.pumpAndSettle();

      expect(find.text(WorkoutValidators.repsRightMessage), findsOneWidget);
      expect(host.service.calls, isNot(contains(startsWith('addSet'))));
    });

    testWidgets(
      'a new set copies the switch and the sides of the previous one',
      (tester) async {
        await pumpCompletedSides(tester, 8, 7);

        await tester.tap(find.text('Dodaj seriju'));
        await tester.pumpAndSettle();

        expect(tester.widget<FilterChip>(toggle.at(1)).selected, isTrue);
        expect(fieldTexts(tester), ['20', '8', '7', '', '20', '8', '7', '']);
      },
    );

    testWidgets('a unilateral target of the plan starts switched on', (
      tester,
    ) async {
      await pumpActive(
        tester,
        workout: makeWorkout(
          exercises: [
            workoutExercise(
              1,
              'Veslanje',
              targets: const [
                PlanTarget(
                  order: 0,
                  setType: SetTypes.normal,
                  targetReps: 10,
                  targetRepsMax: null,
                  targetRir: null,
                  isUnilateral: true,
                ),
              ],
            ),
          ],
        ),
      );

      expect(tester.widget<FilterChip>(toggle).selected, isTrue);
      expect(find.byType(TextField), findsNWidgets(4));
    });
  });

  group('history', () {
    Workout sides(int left, int right) => finishedWorkout(
      exercises: [
        workoutExercise(
          1,
          'Veslanje',
          sets: [
            WorkoutSet(
              id: 11,
              order: 0,
              setType: SetTypes.normal,
              weightKg: 20,
              reps: null,
              isUnilateral: true,
              repsLeft: left,
              repsRight: right,
              rir: null,
              completedAt: DateTime.utc(2026, 12, 20, 17, 5),
            ),
          ],
        ),
      ],
    );

    Future<void> openEdit(WidgetTester tester) async {
      await tester.tap(find.byTooltip('Izmijeni seriju'));
      await tester.pumpAndSettle();
    }

    Future<void> save(WidgetTester tester) async {
      await tester.tap(find.text('Sačuvaj seriju'));
      await tester.pumpAndSettle();
    }

    Future<void> switchSides(WidgetTester tester) async {
      await tester.tap(
        find.widgetWithText(SwitchListTile, 'Unilateralna serija'),
      );
      await tester.pumpAndSettle();
    }

    Finder field(String label) => find.widgetWithText(TextFormField, label);

    testWidgets('the details show both sides', (tester) async {
      await pumpDetails(tester, sides(8, 7));

      expect(find.text('20 kg × L 8 / D 7'), findsOneWidget);
    });

    testWidgets('editing the sides validates each and saves them', (
      tester,
    ) async {
      final service = await pumpDetails(tester, sides(8, 7));
      await openEdit(tester);

      await tester.enterText(field('Ponavljanja lijevo'), '0');
      await tester.enterText(field('Ponavljanja desno'), '');
      await save(tester);
      expect(find.text(WorkoutValidators.repsLeftMessage), findsOneWidget);
      expect(find.text(WorkoutValidators.repsRightMessage), findsOneWidget);
      expect(service.calls, isNot(contains('updateSet 11')));

      await tester.enterText(field('Ponavljanja lijevo'), '9');
      await tester.enterText(field('Ponavljanja desno'), '6');
      await save(tester);

      expect(service.sentSets.single['sides'], (9, 6));
      expect(find.text('20 kg × L 9 / D 6'), findsOneWidget);
      expect(find.textContaining('Volumen: 300 kg'), findsOneWidget);
    });

    testWidgets('switching off asks only when the sides differ', (
      tester,
    ) async {
      final service = await pumpDetails(tester, sides(8, 7));
      await openEdit(tester);

      await switchSides(tester);
      await tester.tap(find.text('Isključi'));
      await tester.pumpAndSettle();
      await save(tester);
      expect(service.sentSets.single['reps'], 8);

      await openEdit(tester);
      await switchSides(tester);
      expect(field('Ponavljanja lijevo'), findsOneWidget);
      await switchSides(tester);

      expect(find.text(dialogTitle), findsNothing);
      expect(field('Ponavljanja'), findsOneWidget);
    });
  });
}
