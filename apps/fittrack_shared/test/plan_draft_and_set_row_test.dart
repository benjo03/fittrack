import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/semantics.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

PlanDraft validDraft() => PlanDraft(
  name: 'Plan',
  splitTypeId: 1,
  durationWeeks: 8,
  price: 19.5,
  workouts: [
    PlanWorkoutDraft(
      name: 'Dan A',
      exercises: [
        PlanExerciseDraft(
          exerciseId: 5,
          exerciseName: 'Čučanj',
          muscleGroupName: 'Noge',
          imageUrl: null,
          sets: [PlanSetDraft(targetReps: 8, targetRepsMax: 12)],
        ),
      ],
    ),
  ],
);

void main() {
  test('a replaced exercise keeps the row and its sets', () {
    final row = PlanExerciseDraft(
      id: 11,
      exerciseId: 5,
      exerciseName: 'Čučanj',
      muscleGroupName: 'Noge',
      imageUrl: null,
      sets: [
        PlanSetDraft(
          id: 21,
          targetReps: 6,
          targetRepsMax: 8,
          targetRir: 2,
          isUnilateral: true,
        ),
      ],
    );

    final replaced = row.replacedWith(
      const Exercise(
        id: 6,
        name: 'Mrtvo dizanje',
        muscleGroupId: 2,
        muscleGroupName: 'Leđa',
        equipmentTypeId: 1,
        equipmentTypeName: 'Šipka',
        description: null,
        imageUrl: '/exercises/6/image',
        isCustom: false,
        canEdit: false,
        planUsageCount: 0,
      ),
    );

    expect(replaced.id, 11);
    expect(replaced.exerciseId, 6);
    expect(replaced.exerciseName, 'Mrtvo dizanje');
    expect(replaced.muscleGroupName, 'Leđa');
    expect(replaced.imageUrl, '/exercises/6/image');
    expect(replaced.sets.single.toJson(), row.sets.single.toJson());
  });

  group('plan draft validator', () {
    test('a valid draft has no errors', () {
      expect(PlanDraftValidator.validate(validDraft()), isEmpty);
    });

    test('errors use the API field names, basic fields first', () {
      final draft = PlanDraft(workouts: [PlanWorkoutDraft()]);

      final errors = PlanDraftValidator.validate(draft);

      expect(errors.keys, [
        'name',
        'splitTypeId',
        'durationWeeks',
        'price',
        'workouts[0].name',
        'workouts[0].exercises',
      ]);
      expect(errors['workouts[0].exercises'], PlanValidators.exercisesMessage);
    });

    test('set errors name the set, also for a range below its start', () {
      final draft = validDraft();
      final set = draft.workouts[0].exercises[0].sets[0];
      set
        ..targetReps = 10
        ..targetRepsMax = 9
        ..targetRir = 11;

      final errors = PlanDraftValidator.validate(draft);

      expect(
        errors['workouts[0].exercises[0].sets[0].targetRepsMax'],
        PlanValidators.repsRangeMessage,
      );
      expect(
        errors['workouts[0].exercises[0].sets[0].targetRir'],
        PlanValidators.rirMessage,
      );
      set.targetRepsMax = 101;
      expect(
        PlanDraftValidator.validate(
          draft,
        )['workouts[0].exercises[0].sets[0].targetRepsMax'],
        PlanValidators.repsMaxMessage,
      );
    });

    test('the price is checked after reading: range and two decimals', () {
      final draft = validDraft()..price = 9.999;
      expect(
        PlanDraftValidator.validate(draft)['price'],
        PlanValidators.priceDecimalsMessage,
      );
      draft.price = 1.5;
      expect(
        PlanDraftValidator.validate(draft)['price'],
        PlanValidators.priceMessage,
      );
      draft.price = 9.99;
      expect(PlanDraftValidator.validate(draft), isEmpty);
    });

    test('limits of workouts, exercises and sets are enforced', () {
      final draft = validDraft();
      draft.workouts[0].exercises[0].sets.addAll([
        for (var i = 0; i < PlanLimits.maxSetsPerExercise; i++)
          PlanSetDraft(targetReps: 8),
      ]);

      expect(
        PlanDraftValidator.validate(draft)['workouts[0].exercises[0].sets'],
        PlanValidators.setsMessage,
      );
    });

    test('locations are told in words and belong to a tab', () {
      expect(
        PlanDraftValidator.describeLocation(
          'workouts[0].exercises[1].sets[2].targetReps',
        ),
        'Trening 1, vježba 2, serija 3',
      );
      expect(
        PlanDraftValidator.describeLocation('workouts[2].name'),
        'Trening 3',
      );
      expect(PlanDraftValidator.describeLocation('price'), '');
      expect(PlanDraftValidator.isWorkoutPath('workouts[0].name'), isTrue);
      expect(PlanDraftValidator.isWorkoutPath('price'), isFalse);
    });
  });

  group('plan draft json', () {
    test('the range is sent and a fixed number sends null', () {
      final draft = validDraft();
      draft.workouts[0].exercises[0].sets.add(PlanSetDraft(targetReps: 5));

      final sets =
          ((draft.toJson()['workouts'] as List).single['exercises'] as List)
                  .single['sets']
              as List;

      expect(sets[0]['targetReps'], 8);
      expect(sets[0]['targetRepsMax'], 12);
      expect(sets[1]['targetRepsMax'], isNull);
    });

    test('a read plan keeps the range and ids', () {
      final draft = PlanDraft.fromJson({
        'id': 3,
        'name': 'Plan',
        'description': null,
        'splitTypeId': 1,
        'durationWeeks': 4,
        'price': 9.5,
        'isPublished': true,
        'workouts': [
          {
            'id': 7,
            'name': 'A',
            'exercises': [
              {
                'id': 8,
                'exerciseId': 5,
                'exerciseName': 'Čučanj',
                'muscleGroupName': 'Noge',
                'exerciseImageUrl': null,
                'sets': [
                  {
                    'id': 9,
                    'setType': 'WarmUp',
                    'targetReps': 6,
                    'targetRepsMax': 8,
                    'targetRir': null,
                    'isUnilateral': true,
                  },
                ],
              },
            ],
          },
        ],
      });

      final set = draft.workouts[0].exercises[0].sets[0];
      expect(set.targetRepsMax, 8);
      expect(set.isWarmUp, isTrue);
      expect(draft.workouts[0].exercises[0].isAllUnilateral, isTrue);
      expect(set.toJson()['id'], 9);
    });

    test('the unilateral switch of an exercise sets every set', () {
      final exercise = validDraft().workouts[0].exercises[0]
        ..sets.add(PlanSetDraft(targetReps: 8));

      expect(exercise.isAllUnilateral, isFalse);
      exercise.setAllUnilateral(true);
      expect(exercise.sets.every((set) => set.isUnilateral), isTrue);
      expect(exercise.isAllUnilateral, isTrue);
    });
  });

  group('set row', () {
    Future<void> pumpRow(
      WidgetTester tester, {
      bool canRemove = true,
      bool isWarmUp = false,
      String? error,
      List<String>? log,
    }) => tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.dark(),
        home: Scaffold(
          body: SetRow(
            dismissKey: const ValueKey('row'),
            numberLabel: isWarmUp ? 'W' : '1',
            isWarmUp: isWarmUp,
            onToggleType: () => log?.add('toggle'),
            columns: const [SetColumn('Od'), SetColumn('Do')],
            cells: [
              CompactNumberField(
                initialValue: 8,
                semanticLabel: 'Od',
                onChanged: (value) => log?.add('from $value'),
              ),
              CompactNumberField(
                initialValue: null,
                semanticLabel: 'Do',
                hint: '—',
                hasError: error != null,
                onChanged: (value) => log?.add('to $value'),
              ),
            ],
            canRemove: canRemove,
            onRemove: () => log?.add('remove'),
            onRemoveBlocked: () => log?.add('blocked'),
            error: error,
            accessibilityActions: {
              'Ukloni seriju': () => log?.add('semantic remove'),
            },
          ),
        ),
      ),
    );

    testWidgets('the number chip switches the type and warm-up shows W', (
      tester,
    ) async {
      final log = <String>[];
      await pumpRow(tester, log: log);

      await tester.tap(find.text('1'));

      expect(log, ['toggle']);
      await pumpRow(tester, isWarmUp: true);
      expect(find.text('W'), findsOneWidget);
    });

    testWidgets('a swipe to the left over a field removes the row', (
      tester,
    ) async {
      final log = <String>[];
      await pumpRow(tester, log: log);

      await tester.drag(
        find.byType(CompactNumberField).first,
        const Offset(-500, 0),
      );
      await tester.pumpAndSettle();

      expect(log, ['remove']);
    });

    testWidgets('a row that cannot be removed springs back and says so', (
      tester,
    ) async {
      final log = <String>[];
      await pumpRow(tester, canRemove: false, log: log);

      await tester.drag(find.byType(SetRow), const Offset(-500, 0));
      await tester.pumpAndSettle();

      expect(log, ['blocked']);
      expect(find.byType(SetRow), findsOneWidget);
    });

    testWidgets('a tap on a cell focuses it and typing reports a number', (
      tester,
    ) async {
      final log = <String>[];
      await pumpRow(tester, log: log);

      await tester.tap(find.byType(CompactNumberField).last);
      await tester.pump();
      await tester.enterText(find.byType(EditableText).last, '12');

      expect(log, ['to 12']);
    });

    testWidgets('the error is written under the row', (tester) async {
      await pumpRow(tester, error: 'Poruka greške.');

      expect(find.text('Poruka greške.'), findsOneWidget);
    });

    testWidgets('screen readers get the actions of the row', (tester) async {
      final handle = tester.ensureSemantics();
      final log = <String>[];
      await pumpRow(tester, log: log);

      final data = tester.getSemantics(find.byType(SetRow).first);
      final actions = data.getSemanticsData().customSemanticsActionIds;
      expect(actions, isNotEmpty);
      expect(
        actions!.map((id) => CustomSemanticsAction.getAction(id)?.label),
        contains('Ukloni seriju'),
      );
      handle.dispose();
    });
  });
}
