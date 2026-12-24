import 'package:fittrack_mobile/screens/active_workout_page.dart';
import 'package:fittrack_mobile/screens/workout_end_time_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

// Long enough ago that the six hour limit, not "now", ends the range.
final _start = DateTime.now().toUtc().subtract(const Duration(days: 3));

DateTime _after(int minutes, [int seconds = 0]) =>
    _start.add(Duration(minutes: minutes, seconds: seconds));

WorkoutSet _setAt(DateTime completedAt) => WorkoutSet(
  id: 11,
  order: 0,
  setType: SetTypes.normal,
  weightKg: 60,
  reps: 8,
  rir: null,
  completedAt: completedAt,
);

/// The last set was completed 20:37 after the start, so the range is 21 to 381.
Workout _finished(DateTime endedAt) => Workout(
  id: 5,
  name: 'Noge',
  status: WorkoutStatuses.completed,
  startedAt: _start,
  endedAt: endedAt,
  volumeKg: 0,
  exercises: [
    workoutExercise(1, 'Čučanj', sets: [_setAt(_after(20, 37))]),
  ],
);

Workout _forgotten({bool withSet = true}) => Workout(
  id: 5,
  name: 'Noge',
  status: WorkoutStatuses.inProgress,
  startedAt: _start,
  endedAt: null,
  volumeKg: 0,
  exercises: [
    workoutExercise(1, 'Čučanj', sets: [if (withSet) _setAt(_after(65))]),
  ],
  isForgotten: true,
);

void _tallView(WidgetTester tester) {
  tester.view.physicalSize = const Size(800, 2000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

Future<FakeWorkoutService> _pumpEndPage(
  WidgetTester tester,
  DateTime endedAt,
) async {
  _tallView(tester);
  final workout = _finished(endedAt);
  final service = FakeWorkoutService(current: workout);
  await tester.pumpWidget(
    workoutApp(WorkoutEndTimePage(service: service, workout: workout)),
  );
  await tester.pumpAndSettle();
  return service;
}

Future<FakeWorkoutService> _pumpForgotten(
  WidgetTester tester,
  Workout workout,
) async {
  _tallView(tester);
  final service = FakeWorkoutService(current: workout);
  await tester.pumpWidget(
    workoutApp(
      ActiveWorkoutPage(
        workout: workout,
        service: service,
        exercises: FakeWorkoutExercises(),
        muscleGroups: FakeOptions(),
        equipmentTypes: FakeOptions(),
        restTimerPreference: MemoryRestTimerPreference(),
      ),
    ),
  );
  // The elapsed time ticks every second, so the page never settles by itself.
  await tester.pump();
  await tester.pump(const Duration(milliseconds: 500));
  return service;
}

Future<void> _tap(WidgetTester tester, Finder finder) async {
  await tester.tap(finder);
  await tester.pump();
  await tester.pump(const Duration(milliseconds: 500));
}

final _plus = find.widgetWithIcon(IconButton, Icons.add);
final _minus = find.widgetWithIcon(IconButton, Icons.remove);

bool _buttonEnabled(WidgetTester tester, Finder button) =>
    tester.widget<IconButton>(button).onPressed != null;

bool _saveEnabled(WidgetTester tester) =>
    tester
        .widget<FilledButton>(find.widgetWithText(FilledButton, 'Sačuvaj'))
        .onPressed !=
    null;

String _label(int minutes, [int seconds = 0]) =>
    WorkoutFormat.endLabel(_start, _after(minutes, seconds));

void main() {
  group('end time page', () {
    testWidgets('untouched, it shows the stored end and cannot be saved', (
      tester,
    ) async {
      final service = await _pumpEndPage(tester, _after(65, 37));

      expect(find.text(_label(65, 37)), findsOneWidget);
      expect(find.text('Od 21 min do 6 h 21 min.'), findsOneWidget);
      expect(_saveEnabled(tester), isFalse);
      await tester.tap(find.text('Sačuvaj'), warnIfMissed: false);
      await tester.pumpAndSettle();
      expect(service.calls, isEmpty);
    });

    testWidgets('"+" sends the start plus whole minutes', (tester) async {
      final service = await _pumpEndPage(tester, _after(65, 37));

      await _tap(tester, _plus);
      expect(find.text(_label(66)), findsOneWidget);
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.endTimes, [_after(66)]);
    });

    testWidgets('back at the stored minute there is nothing to save', (
      tester,
    ) async {
      await _pumpEndPage(tester, _after(65, 37));

      await _tap(tester, _minus);
      expect(_saveEnabled(tester), isTrue);
      await _tap(tester, _plus);

      expect(find.text(_label(65, 37)), findsOneWidget);
      expect(_saveEnabled(tester), isFalse);
    });

    testWidgets('a stored minute below the range is shown until touched', (
      tester,
    ) async {
      // A "last set" finish: the stored end is the last set itself.
      final service = await _pumpEndPage(tester, _after(20, 37));

      expect(find.text(_label(20, 37)), findsOneWidget);
      expect(_buttonEnabled(tester, _minus), isFalse);
      expect(tester.widget<Slider>(find.byType(Slider)).value, 21);
      await _tap(tester, _plus);
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.endTimes, [_after(21)]);
    });

    testWidgets('a stored duration above the range is kept until touched', (
      tester,
    ) async {
      await _pumpEndPage(tester, _after(1800));

      expect(find.text(_label(1800)), findsOneWidget);
      expect(
        find.text('Sačuvano trajanje je duže od raspona klizača.'),
        findsOneWidget,
      );
      expect(_buttonEnabled(tester, _plus), isFalse);
      expect(_saveEnabled(tester), isFalse);
      await _tap(tester, _minus);

      expect(find.text(_label(381)), findsOneWidget);
      expect(_saveEnabled(tester), isTrue);
    });

    testWidgets('dragging the slider chooses a duration', (tester) async {
      final service = await _pumpEndPage(tester, _after(65));

      await tester.drag(find.byType(Slider), const Offset(2000, 0));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.endTimes, [_after(381)]);
    });

    testWidgets('a server message shows under the control', (tester) async {
      final service = await _pumpEndPage(tester, _after(65));
      service.failure = const ApiException(
        'Neispravan zahtjev.',
        statusCode: 400,
        fieldErrors: {
          'endedAt': ['Vrijeme završetka ne može biti u budućnosti.'],
        },
      );

      await _tap(tester, _plus);
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(
        find.text('Vrijeme završetka ne može biti u budućnosti.'),
        findsOneWidget,
      );
    });
  });

  group('forgotten workout', () {
    testWidgets('finishes at the last set by default', (tester) async {
      final service = await _pumpForgotten(tester, _forgotten());

      expect(find.text('Zaboravljen trening'), findsOneWidget);
      expect(find.text('Trajanje: 1 h 05 min'), findsOneWidget);
      await _tap(tester, find.text('Završi trening'));

      expect(service.finished.single.endMode, WorkoutEndModes.lastSet);
      expect(service.finished.single.endedAt, isNull);
    });

    testWidgets('"Sada" sends the Now mode without a time', (tester) async {
      final service = await _pumpForgotten(tester, _forgotten());

      await _tap(tester, find.text('Sada'));
      await _tap(tester, find.text('Završi trening'));

      expect(service.finished.single.endMode, WorkoutEndModes.now);
      expect(service.finished.single.endedAt, isNull);
    });

    testWidgets('a chosen duration is sent as the Custom end', (tester) async {
      final service = await _pumpForgotten(tester, _forgotten());

      await _tap(tester, find.text('Odabrano trajanje'));
      expect(find.text(_label(65)), findsOneWidget);
      await _tap(tester, _plus);
      await _tap(tester, _plus);
      await _tap(tester, find.text('Završi trening'));

      expect(service.finished.single.endMode, WorkoutEndModes.custom);
      expect(service.finished.single.endedAt, _after(67));
    });

    testWidgets('"Nastavi trening" sends nothing', (tester) async {
      final service = await _pumpForgotten(tester, _forgotten());

      await _tap(tester, find.text('Nastavi trening'));

      expect(find.text('Zaboravljen trening'), findsNothing);
      expect(service.calls, isEmpty);
    });

    testWidgets('without a completed set it offers only to discard', (
      tester,
    ) async {
      final service = await _pumpForgotten(tester, _forgotten(withSet: false));

      expect(find.text('Završi trening'), findsNothing);
      await _tap(tester, find.text('Odbaci trening'));
      await _tap(tester, find.widgetWithText(FilledButton, 'Odbaci'));

      expect(service.calls, ['discard']);
    });

    testWidgets('the ordinary "Završi" button sends the Now mode', (
      tester,
    ) async {
      final service = await _pumpForgotten(tester, _forgotten());
      await _tap(tester, find.text('Nastavi trening'));

      await _tap(tester, find.widgetWithText(FilledButton, 'Završi'));
      await _tap(tester, find.widgetWithText(FilledButton, 'Završi').last);

      expect(service.finished.single.endMode, WorkoutEndModes.now);
      expect(service.finished.single.endedAt, isNull);
    });
  });
}
