import 'package:fittrack_mobile/screens/progress_page.dart';
import 'package:fittrack_mobile/widgets/weight_chart.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'progress_fakes.dart';
import 'workout_fakes.dart';

WeightProgress weights(List<double> values, {double? target, DateTime? date}) =>
    WeightProgress(
      points: [
        for (var i = 0; i < values.length; i++)
          WeightPoint(date: DateTime(2026, 12, 1 + i), weightKg: values[i]),
      ],
      targetWeightKg: target,
      targetDate: date,
    );

ExerciseRecord record(String name) => ExerciseRecord(
  exerciseName: name,
  muscleGroupName: 'Grudi',
  imageUrl: null,
  maxWeightKg: 62.5,
  maxReps: 12,
  bestSetVolumeKg: 1200,
);

Future<void> pumpProgress(
  WidgetTester tester,
  FakeProgressService service,
) async {
  tester.view.physicalSize = const Size(800, 1600);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    workoutApp(
      ProgressPage(service: service, exercises: FakeWorkoutExercises()),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> openTab(WidgetTester tester, String name) async {
  await tester.tap(find.text(name));
  await tester.pumpAndSettle();
}

Finder get chart => find.descendant(
  of: find.byType(WeightChart),
  matching: find.byType(CustomPaint),
);

Color get targetColor => AppTheme.dark().colorScheme.tertiary;

void main() {
  group('weight', () {
    testWidgets('draws the target line and shows the target date', (
      tester,
    ) async {
      final service = FakeProgressService(
        weightProgress: weights(
          [82.5, 81],
          target: 75.5,
          date: DateTime(2027, 3),
        ),
      );

      await pumpProgress(tester, service);

      expect(
        chart,
        paints
          ..path()
          ..path(color: targetColor),
      );
      expect(find.bySemanticsLabel(RegExp('Cilj: 75,5 kg')), findsOneWidget);
      expect(find.text('Ciljni datum: 01.03.2027.'), findsOneWidget);
      expect(
        find.textContaining('Posljednji: 81 kg · Promjena: -1,5 kg'),
        findsOneWidget,
      );
    });

    testWidgets('draws no target line without a target', (tester) async {
      await pumpProgress(
        tester,
        FakeProgressService(weightProgress: weights([82.5, 81])),
      );

      expect(chart, paints..path());
      expect(chart, isNot(paints..path(color: targetColor)));
      expect(find.bySemanticsLabel(RegExp('Cilj')), findsNothing);
      expect(find.textContaining('Ciljni datum'), findsNothing);
    });

    for (final (name, values) in [
      ('a single entry', [80.0]),
      ('a flat series', [80.0, 80.0, 80.0]),
    ]) {
      testWidgets('draws $name in the middle', (tester) async {
        await pumpProgress(
          tester,
          FakeProgressService(weightProgress: weights(values)),
        );

        expect(tester.takeException(), isNull);
        expect(
          chart,
          paints..circle(color: AppTheme.dark().colorScheme.primary),
        );
        expect(find.textContaining('Promjena: 0 kg'), findsOneWidget);
      });
    }

    test('the scale covers the target and labels with a decimal comma', () {
      final scale = WeightScale.of([80, 82], 70);

      expect(scale.position(70), greaterThan(0));
      expect(scale.position(82), lessThan(1));
      expect(WeightScale.of([80], null).position(80), 0.5);
      expect(WeightScale.of([80], null).ticks.map(WeightScale.label), [
        '79,0',
        '80,0',
        '81,0',
      ]);
    });

    testWidgets('says when the period has no entry', (tester) async {
      await pumpProgress(tester, FakeProgressService());

      expect(find.text('Nema unosa težine u ovom periodu.'), findsOneWidget);
      expect(find.byType(WeightChart), findsNothing);
    });

    testWidgets('keeps the target visible when the period has no entry', (
      tester,
    ) async {
      await pumpProgress(
        tester,
        FakeProgressService(
          weightProgress: weights([], target: 75.5, date: DateTime(2027, 3)),
        ),
      );

      expect(find.text('Cilj: 75,5 kg'), findsOneWidget);
      expect(find.text('Ciljni datum: 01.03.2027.'), findsOneWidget);
    });

    testWidgets('another period is read from the server', (tester) async {
      final service = FakeProgressService();
      await pumpProgress(tester, service);

      await tester.tap(find.text('4 sedmice'));
      await tester.pumpAndSettle();

      expect(service.calls, ['weight 12', 'weight 4']);
    });

    testWidgets('shows the server message and tries again', (tester) async {
      final service = FakeProgressService()
        ..failure = const ApiException('Server nije dostupan.');
      await pumpProgress(tester, service);
      expect(find.text('Server nije dostupan.'), findsOneWidget);

      await tester.tap(find.text('Pokušaj ponovo'));
      await tester.pumpAndSettle();

      expect(find.text('Nema unosa težine u ovom periodu.'), findsOneWidget);
    });
  });

  group('volume', () {
    final weeks = [
      WeekVolume(
        weekStart: DateTime(2026, 12, 14),
        muscleGroups: const [
          MuscleGroupVolume(muscleGroupName: 'Leđa', volumeKg: 1500),
          MuscleGroupVolume(muscleGroupName: 'Grudi', volumeKg: 0),
        ],
      ),
      WeekVolume(weekStart: DateTime(2026, 12, 21), muscleGroups: const []),
    ];

    IconButton button(WidgetTester tester, IconData icon) =>
        tester.widget(find.widgetWithIcon(IconButton, icon));

    testWidgets('starts at the current week and steps between weeks', (
      tester,
    ) async {
      await pumpProgress(tester, FakeProgressService(weeks: weeks));
      await openTab(tester, 'Volumen');

      expect(find.text('21.12.2026. – 27.12.2026.'), findsOneWidget);
      expect(
        find.text('Nema završenih treninga u ovoj sedmici.'),
        findsOneWidget,
      );
      expect(button(tester, Icons.chevron_right).onPressed, isNull);
      expect(
        button(tester, Icons.chevron_right).tooltip,
        'Ovo je tekuća sedmica.',
      );

      await tester.tap(find.byIcon(Icons.chevron_left));
      await tester.pumpAndSettle();

      expect(find.text('Leđa'), findsOneWidget);
      expect(find.text('1.500 kg'), findsOneWidget);
      expect(find.byType(LinearProgressIndicator), findsNWidgets(2));
      expect(button(tester, Icons.chevron_left).onPressed, isNull);
      expect(
        button(tester, Icons.chevron_left).tooltip,
        'Ovo je najstarija sedmica u pregledu.',
      );
    });
  });

  group('records', () {
    testWidgets('lists the three values and loads more', (tester) async {
      final service = FakeProgressService(
        recordList: [for (var i = 10; i < 31; i++) record('Vježba $i')],
      );
      await pumpProgress(tester, service);
      await openTab(tester, 'Rekordi');

      expect(
        find.textContaining(
          'Najveća težina: 62,5 kg\nNajviše ponavljanja: 12\n'
          'Najbolja serija: 1.200 kg',
        ),
        findsWidgets,
      );
      await tester.scrollUntilVisible(
        find.text('Učitaj još'),
        400,
        scrollable: find.byType(Scrollable).last,
      );
      await tester.tap(find.text('Učitaj još'));
      await tester.pumpAndSettle();

      expect(service.calls, containsAllInOrder(['records 1', 'records 2']));
      await tester.scrollUntilVisible(
        find.text('Vježba 30'),
        400,
        scrollable: find.byType(Scrollable).last,
      );
      expect(find.text('Učitaj još'), findsNothing);
    });

    testWidgets('says when there is no record yet', (tester) async {
      await pumpProgress(tester, FakeProgressService());
      await openTab(tester, 'Rekordi');

      expect(
        find.text('Još nemate rekorda. Završite trening.'),
        findsOneWidget,
      );
    });
  });
}
