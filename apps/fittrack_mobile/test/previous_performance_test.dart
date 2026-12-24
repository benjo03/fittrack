import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';
import 'workout_test.dart' show ActiveHost, pumpActive, type;

const question = 'Jesi li siguran da je ovo ispravna težina?';

/// 62,5 kg for 8 reps last time; usual weights are 30 to 90 kg.
const history = PreviousPerformance(
  sets: [PreviousSet(setType: SetTypes.normal, weightKg: 62.5, reps: 8)],
  minUsualWeightKg: 30,
  maxUsualWeightKg: 90,
);

List<String> fieldTexts(WidgetTester tester) => [
  for (final field in tester.widgetList<TextField>(find.byType(TextField)))
    field.controller!.text,
];

List<String?> fieldHints(WidgetTester tester) => [
  for (final field in tester.widgetList<TextField>(find.byType(TextField)))
    field.decoration!.hintText,
];

Future<ActiveHost> pumpWithHistory(
  WidgetTester tester, {
  PreviousPerformance? previous = history,
  List<WorkoutSet> sets = const [],
}) => pumpActive(
  tester,
  workout: makeWorkout(
    exercises: [workoutExercise(1, 'Čučanj', sets: sets, previous: previous)],
  ),
);

Future<void> tick(WidgetTester tester, [int row = 0]) async {
  await tester.tap(find.byType(Checkbox).at(row));
  await tester.pumpAndSettle();
}

bool? ticked(WidgetTester tester, [int row = 0]) =>
    tester.widget<Checkbox>(find.byType(Checkbox).at(row)).value;

Future<void> addSet(WidgetTester tester) async {
  await tester.tap(find.text('Dodaj seriju'));
  await tester.pumpAndSettle();
}

/// Leaves the field that has the focus, which saves a completed set.
Future<void> blur(WidgetTester tester) async {
  FocusManager.instance.primaryFocus!.unfocus();
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('an empty row shows last time as hints', (tester) async {
    await pumpWithHistory(tester);

    expect(fieldTexts(tester), ['', '', '']);
    expect(fieldHints(tester), ['62,5', '8', null]);
  });

  testWidgets('a saved set is shown with a decimal comma', (tester) async {
    await pumpWithHistory(tester, sets: [doneSet(11, weight: 62.5)]);

    expect(fieldTexts(tester), ['62,5', '8', '']);
  });

  testWidgets('ticking the row takes the hints over', (tester) async {
    final host = await pumpWithHistory(tester);

    await tick(tester);

    expect(fieldTexts(tester), ['62,5', '8', '']);
    expect(host.service.sentSets.single, {
      'type': SetTypes.normal,
      'weight': 62.5,
      'reps': 8,
    });
  });

  testWidgets('typed values replace the hints', (tester) async {
    final host = await pumpWithHistory(tester);

    await type(tester, find.byType(TextField).at(0), '70');
    await tick(tester);

    expect(host.service.sentSets.single['weight'], 70);
    expect(host.service.sentSets.single['reps'], 8);
  });

  testWidgets('hints are still shown after a set was saved', (tester) async {
    await pumpWithHistory(tester);
    await addSet(tester);

    await tick(tester);

    expect(fieldHints(tester).sublist(3), ['62,5', '8', null]);
  });

  testWidgets('a new set copies a row with values and leaves an empty one '
      'to the hints', (tester) async {
    await pumpWithHistory(tester);

    await addSet(tester);
    expect(fieldTexts(tester), List.filled(6, ''));
    expect(fieldHints(tester).sublist(3), ['62,5', '8', null]);

    await type(tester, find.byType(TextField).at(3), '50');
    await type(tester, find.byType(TextField).at(4), '12');
    await addSet(tester);
    expect(fieldTexts(tester).sublist(6), ['50', '12', '']);
  });

  testWidgets('a copied bodyweight row takes no weight from last time', (
    tester,
  ) async {
    final host = await pumpWithHistory(
      tester,
      sets: [doneSet(11, weight: 0, reps: 10)],
    );

    await addSet(tester);
    await tick(tester, 1);

    expect(host.service.sentSets.single['weight'], 0);
  });

  testWidgets('a bodyweight exercise hints the reps and no weight', (
    tester,
  ) async {
    final host = await pumpWithHistory(
      tester,
      previous: const PreviousPerformance(
        sets: [PreviousSet(setType: SetTypes.normal, weightKg: 0, reps: 10)],
      ),
    );

    expect(fieldHints(tester), [null, '10', null]);
    await tick(tester);
    expect(host.service.sentSets.single['weight'], 0);
  });

  testWidgets('without history there is no hint from last time', (
    tester,
  ) async {
    await pumpWithHistory(tester, previous: null);

    expect(fieldHints(tester), ['0', null, null]);
  });

  testWidgets('added and swapped exercises get their hints', (tester) async {
    final host = await pumpWithHistory(tester, previous: null);
    host.service.previousByExercise[5] = history;

    await tester.tap(find.text('Dodaj vježbu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zgibovi'));
    await tester.pumpAndSettle();
    expect(fieldHints(tester).sublist(3), ['62,5', '8', null]);

    await tester.tap(find.byTooltip('Radnje nad vježbom').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Ukloni vježbu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Ukloni'));
    await tester.pumpAndSettle();
    expect(fieldHints(tester), ['0', null, null]);
    await tester.tap(find.byTooltip('Radnje nad vježbom'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zamijeni vježbu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zgibovi'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zamijeni'));
    await tester.pumpAndSettle();
    expect(fieldHints(tester), ['62,5', '8', null]);
  });

  group('weight check', () {
    testWidgets('"Ispravi" saves nothing and returns to the weight', (
      tester,
    ) async {
      final host = await pumpWithHistory(tester);
      await type(tester, find.byType(TextField).at(0), '200');

      await tick(tester);
      expect(find.text(question), findsOneWidget);
      await tester.tap(find.text('Ispravi'));
      await tester.pumpAndSettle();

      expect(ticked(tester), isFalse);
      expect(host.service.sentSets, isEmpty);
      expect(
        tester
            .widget<TextField>(find.byType(TextField).at(0))
            .focusNode!
            .hasFocus,
        isTrue,
      );
    });

    testWidgets(
      '"Potvrdi" completes the set and reps or RIR do not ask again',
      (tester) async {
        final host = await pumpWithHistory(tester);
        await type(tester, find.byType(TextField).at(0), '200');

        await tick(tester);
        await tester.tap(find.text('Potvrdi'));
        await tester.pumpAndSettle();
        expect(ticked(tester), isTrue);
        expect(host.service.sentSets.single['weight'], 200);

        await type(tester, find.byType(TextField).at(1), '5');
        await blur(tester);
        await type(tester, find.byType(TextField).at(2), '2');
        await blur(tester);

        expect(find.text(question), findsNothing);
        expect(host.service.sentSets.last['reps'], 5);
      },
    );

    testWidgets('a new weight of a completed set is asked about', (
      tester,
    ) async {
      final host = await pumpWithHistory(tester, sets: [doneSet(11)]);

      await type(tester, find.byType(TextField).at(0), '10');
      await blur(tester);
      expect(find.text(question), findsOneWidget);
      await tester.tap(find.text('Ispravi'));
      await tester.pumpAndSettle();
      expect(host.service.sentSets, isEmpty);

      await type(tester, find.byType(TextField).at(0), '65');
      await blur(tester);
      expect(find.text(question), findsNothing);
      expect(host.service.sentSets.single['weight'], 65);
    });

    testWidgets('a weight at the limit and a warm-up are not asked about', (
      tester,
    ) async {
      final host = await pumpWithHistory(tester);
      await type(tester, find.byType(TextField).at(0), '90');
      await tick(tester);
      expect(find.text(question), findsNothing);

      await addSet(tester);
      await tester.tap(find.text('2'));
      await tester.pumpAndSettle();
      await type(tester, find.byType(TextField).at(3), '200');
      await tick(tester, 1);
      expect(find.text(question), findsNothing);
      expect(host.service.sentSets.last['weight'], 200);
    });
  });
}
