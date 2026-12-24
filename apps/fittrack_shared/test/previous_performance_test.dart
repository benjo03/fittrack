import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

PreviousSet normal(double weight, int reps) =>
    PreviousSet(setType: SetTypes.normal, weightKg: weight, reps: reps);

const sides = PreviousSet(
  setType: SetTypes.normal,
  weightKg: 20,
  reps: null,
  isUnilateral: true,
  repsLeft: 8,
  repsRight: 7,
);

void main() {
  test('reads an exercise with the sets of last time and the range', () {
    final exercise = WorkoutExercise.fromJson({
      'id': 1,
      'exerciseId': 2,
      'exerciseName': 'Potisak',
      'muscleGroupName': 'Grudi',
      'order': 0,
      'sets': <dynamic>[],
      'targets': <dynamic>[],
      'previous': {
        'sets': [
          {
            'setType': 'Normal',
            'weightKg': 62.5,
            'reps': 8,
            'isUnilateral': false,
          },
        ],
        'minUsualWeightKg': 30,
        'maxUsualWeightKg': 90,
      },
    });

    expect(exercise.previous!.sets.single.weightKg, 62.5);
    expect(exercise.previous!.minUsualWeightKg, 30);
    expect(exercise.previous!.maxUsualWeightKg, 90);
  });

  test('matches sets by type and position; extra sets take the last', () {
    final previous = PreviousPerformance(
      sets: [
        const PreviousSet(setType: SetTypes.warmUp, weightKg: 30, reps: 10),
        normal(60, 8),
        normal(65, 6),
      ],
    );

    expect(previous.setFor(SetTypes.normal, 0)!.weightKg, 60);
    expect(previous.setFor(SetTypes.normal, 1)!.weightKg, 65);
    expect(previous.setFor(SetTypes.normal, 5)!.weightKg, 65);
    expect(previous.setFor(SetTypes.warmUp, 1)!.weightKg, 30);
    expect(
      PreviousPerformance(sets: [normal(60, 8)]).setFor(SetTypes.warmUp, 0),
      isNull,
    );
  });

  test('hints follow the unilateral switch of the row', () {
    expect(sides.repsHint, 8);
    expect((sides.repsLeftHint, sides.repsRightHint), (8, 7));
    expect((normal(20, 9).repsLeftHint, normal(20, 9).repsRightHint), (9, 9));
    expect(normal(0, 10).weightHint, isNull);
  });

  test('only a weight strictly outside the range is unusual', () {
    const previous = PreviousPerformance(
      sets: [],
      minUsualWeightKg: 30,
      maxUsualWeightKg: 90,
    );

    expect(previous.isUnusualWeight(30), isFalse);
    expect(previous.isUnusualWeight(90), isFalse);
    expect(previous.isUnusualWeight(29.5), isTrue);
    expect(previous.isUnusualWeight(90.5), isTrue);
    expect(previous.isUnusualWeight(0), isFalse);
    expect(const PreviousPerformance(sets: []).isUnusualWeight(500), isFalse);
  });

  testWidgets('the confirm dialog can name its cancel button', (tester) async {
    bool? answer;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) => TextButton(
            onPressed: () async => answer = await showConfirmDialog(
              context,
              title: 'Naslov',
              message: 'Poruka',
              confirmLabel: 'Potvrdi',
              cancelLabel: 'Ispravi',
            ),
            child: const Text('otvori'),
          ),
        ),
      ),
    );
    await tester.tap(find.text('otvori'));
    await tester.pumpAndSettle();

    expect(find.text('Otkaži'), findsNothing);
    await tester.tap(find.text('Ispravi'));
    await tester.pumpAndSettle();
    expect(answer, isFalse);
  });
}
