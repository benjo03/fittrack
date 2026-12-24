import 'package:fittrack_mobile/workout/active_workout_controller.dart';
import 'package:fittrack_mobile/screens/active_workout_page.dart';
import 'package:fittrack_mobile/screens/client_home_screen.dart';
import 'package:fittrack_mobile/screens/custom_exercise_page.dart';
import 'package:fittrack_mobile/screens/workout_start_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'progress_fakes.dart';
import 'workout_fakes.dart';

class ActiveHost {
  ActiveHost({Workout? workout, MemoryRestTimerPreference? preference})
    : service = FakeWorkoutService(current: workout ?? makeWorkout()),
      preference = preference ?? MemoryRestTimerPreference();

  final FakeWorkoutService service;
  final MemoryRestTimerPreference preference;
  final exercises = FakeWorkoutExercises();
  String? closedWith;
  bool closed = false;
}

Future<ActiveHost> pumpActive(
  WidgetTester tester, {
  Workout? workout,
  MemoryRestTimerPreference? preference,
}) async {
  tester.view.physicalSize = const Size(800, 2400);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final host = ActiveHost(workout: workout, preference: preference);
  await tester.pumpWidget(
    workoutApp(
      Builder(
        builder: (context) => Scaffold(
          body: Center(
            child: FilledButton(
              onPressed: () async {
                final result = await Navigator.of(context)
                    .push<ActiveWorkoutResult>(
                      MaterialPageRoute(
                        builder: (_) => ActiveWorkoutPage(
                          workout: host.service.current!,
                          service: host.service,
                          exercises: host.exercises,
                          muscleGroups: FakeOptions(),
                          equipmentTypes: FakeOptions(),
                          restTimerPreference: host.preference,
                        ),
                      ),
                    );
                host
                  ..closedWith = result?.message
                  ..closed = true;
              },
              child: const Text('otvori'),
            ),
          ),
        ),
      ),
    ),
  );
  await tester.tap(find.text('otvori'));
  await tester.pumpAndSettle();
  return host;
}

Future<void> type(WidgetTester tester, Finder finder, String text) async {
  await tester.tap(finder, warnIfMissed: false);
  await tester.pump();
  await tester.enterText(finder, text);
  await tester.pump();
}

List<String> recordBuzzes(WidgetTester tester) {
  final buzzes = <String>[];
  final messenger = tester.binding.defaultBinaryMessenger;
  messenger.setMockMethodCallHandler(SystemChannels.platform, (call) async {
    if (call.method == 'HapticFeedback.vibrate') {
      buzzes.add(call.method);
    }
    return null;
  });
  addTearDown(
    () => messenger.setMockMethodCallHandler(SystemChannels.platform, null),
  );
  return buzzes;
}

Future<void> completeFirstSet(WidgetTester tester) async {
  await type(tester, find.byType(TextField).at(1), '8');
  await tester.tap(find.byType(Checkbox));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('the elapsed time starts at the server time and never goes '
      'below zero', (tester) async {
    await pumpActive(
      tester,
      workout: makeWorkout(
        startedAt: DateTime.now().toUtc().add(const Duration(minutes: 5)),
      ),
    );

    expect(find.textContaining('0:00:0'), findsOneWidget);
  });

  testWidgets('finish is disabled with the reason until a set is completed', (
    tester,
  ) async {
    await pumpActive(tester);

    final finish = tester.widget<FilledButton>(
      find.widgetWithText(FilledButton, 'Završi'),
    );
    expect(finish.onPressed, isNull);
    expect(
      find.text('Završi bar jednu seriju da bi mogao završiti trening.'),
      findsOneWidget,
    );
  });

  testWidgets('completing a set without reps shows the message under the row '
      'and sends nothing', (tester) async {
    final host = await pumpActive(tester);

    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(find.text(WorkoutValidators.repsMessage), findsOneWidget);
    expect(host.service.calls, isNot(contains(startsWith('addSet'))));
  });

  testWidgets('completing a set saves the typed values first, then completes '
      'it, then starts the rest timer', (tester) async {
    final host = await pumpActive(
      tester,
      preference: MemoryRestTimerPreference(isEnabled: true),
    );

    final fields = find.byType(TextField);
    await type(tester, fields.at(0), '62,5');
    await type(tester, fields.at(1), '8');
    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(host.service.calls.where((c) => c != 'active'), [
      'addSet 1',
      'completeSet 100',
    ]);
    expect(host.service.sentSets.single['weight'], 62.5);
    expect(host.service.sentSets.single['reps'], 8);
    expect(find.textContaining('Odmor: 1:'), findsOneWidget);
    expect(find.textContaining('serija: 1'), findsOneWidget);
    final finish = tester.widget<FilledButton>(
      find.widgetWithText(FilledButton, 'Završi'),
    );
    expect(finish.onPressed, isNotNull);
    final checkbox = tester.widget<Checkbox>(find.byType(Checkbox));
    expect(checkbox.value, isTrue);
    expect(checkbox.onChanged, isNotNull);

    await tester.tap(find.text('Preskoči'));
    await tester.pump();
  });

  group('untick a completed set', () {
    bool isTicked(WidgetTester tester) =>
        tester.widget<Checkbox>(find.byType(Checkbox)).value!;

    Future<void> tick(WidgetTester tester) async {
      await tester.tap(find.byType(Checkbox));
      await tester.pumpAndSettle();
    }

    Workout withDoneSet({PreviousPerformance? previous}) => makeWorkout(
      exercises: [
        workoutExercise(1, 'Čučanj', sets: [doneSet(10)], previous: previous),
      ],
    );

    Future<void> swipe(WidgetTester tester) async {
      await tester.drag(find.byType(Dismissible), const Offset(-600, 0));
      await tester.pumpAndSettle();
    }

    testWidgets('unticks, keeps the values, stops counting and can be ticked '
        'again', (tester) async {
      final host = await pumpActive(tester, workout: withDoneSet());

      await tick(tester);

      expect(host.service.calls, ['uncompleteSet 10']);
      expect(isTicked(tester), isFalse);
      expect(find.text('60'), findsOneWidget);
      expect(find.text('8'), findsOneWidget);
      expect(find.textContaining('serija: 0'), findsOneWidget);
      final finish = tester.widget<FilledButton>(
        find.widgetWithText(FilledButton, 'Završi'),
      );
      expect(finish.onPressed, isNull);

      await tick(tester);

      expect(host.service.calls, [
        'uncompleteSet 10',
        'updateSet 10',
        'completeSet 10',
      ]);
      expect(isTicked(tester), isTrue);
    });

    testWidgets('the rest timer starts on a tick, never on an untick, and a '
        'running one keeps running', (tester) async {
      await pumpActive(
        tester,
        workout: withDoneSet(),
        preference: MemoryRestTimerPreference(isEnabled: true),
      );

      await tick(tester);
      expect(find.textContaining('Odmor: '), findsNothing);
      await tick(tester);
      expect(find.textContaining('Odmor: '), findsOneWidget);
      await tick(tester);
      expect(find.textContaining('Odmor: '), findsOneWidget);

      await tester.tap(find.text('Preskoči'));
      await tester.pump();
    });

    testWidgets('a failed untick keeps the tick and shows the message', (
      tester,
    ) async {
      final host = await pumpActive(tester, workout: withDoneSet());
      host.service.failure = const ApiException('Trening je već završen.');

      await tick(tester);

      expect(isTicked(tester), isTrue);
      expect(find.text('Trening je već završen.'), findsOneWidget);
    });

    testWidgets('an edit of an unticked set is saved when the field loses '
        'focus', (tester) async {
      final host = await pumpActive(tester, workout: withDoneSet());
      await tick(tester);

      await type(tester, find.byType(TextField).at(1), '9');
      FocusManager.instance.primaryFocus?.unfocus();
      await tester.pumpAndSettle();

      expect(host.service.calls, ['uncompleteSet 10', 'updateSet 10']);
      expect(host.service.sentSets.single['reps'], 9);
      expect(isTicked(tester), isFalse);
    });

    testWidgets('ticking an unchanged weight again asks no weight question', (
      tester,
    ) async {
      final host = await pumpActive(
        tester,
        // 60 kg is outside the usual 20 to 30 kg.
        workout: withDoneSet(
          previous: const PreviousPerformance(
            sets: [],
            minUsualWeightKg: 20,
            maxUsualWeightKg: 30,
          ),
        ),
      );

      await tick(tester);
      await tick(tester);

      expect(find.text('Provjerite težinu'), findsNothing);
      expect(isTicked(tester), isTrue);

      await tick(tester);
      await type(tester, find.byType(TextField).at(0), '90');
      await tick(tester);

      expect(find.text('Provjerite težinu'), findsOneWidget);
      expect(
        host.service.calls.where((call) => call.startsWith('completeSet')),
        hasLength(1),
      );
    });

    testWidgets('swiping an unticked saved set asks before it is deleted', (
      tester,
    ) async {
      final host = await pumpActive(tester, workout: withDoneSet());
      await tick(tester);

      await swipe(tester);
      expect(find.text('Ukloniti seriju?'), findsOneWidget);
      expect(
        find.text('Serija će biti uklonjena iz treninga.'),
        findsOneWidget,
      );
      await tester.tap(find.text('Otkaži'));
      await tester.pumpAndSettle();
      expect(host.service.calls, ['uncompleteSet 10']);
      expect(find.byType(Checkbox), findsOneWidget);

      await swipe(tester);
      await tester.tap(find.widgetWithText(FilledButton, 'Ukloni'));
      await tester.pumpAndSettle();

      expect(host.service.calls, ['uncompleteSet 10', 'removeSet 10']);
      expect(find.byType(Checkbox), findsNothing);
    });

    testWidgets('a row that is only on the phone is removed without a '
        'question', (tester) async {
      final host = await pumpActive(tester);

      await swipe(tester);

      expect(find.text('Ukloniti seriju?'), findsNothing);
      expect(find.byType(Checkbox), findsNothing);
      expect(host.service.calls, isEmpty);
    });
  });

  testWidgets('by default completing a set starts no rest timer and does not '
      'buzz', (tester) async {
    final buzzes = recordBuzzes(tester);
    await pumpActive(tester);

    await completeFirstSet(tester);
    await tester.pump(const Duration(minutes: 4));

    expect(find.textContaining('Odmor:'), findsNothing);
    expect(find.text('Tajmer odmora isključen'), findsOneWidget);
    expect(find.byType(DropdownButton<int>), findsNothing);
    expect(buzzes, isEmpty);
  });

  testWidgets('the switch and the duration are still set after the page is '
      'opened again', (tester) async {
    final host = await pumpActive(tester);

    await tester.tap(find.byType(Switch));
    await tester.pumpAndSettle();
    await tester.tap(find.byType(DropdownButton<int>));
    await tester.pumpAndSettle();
    await tester.tap(find.text('180 s').last);
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Nazad'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('otvori'));
    await tester.pumpAndSettle();

    expect(host.preference.isEnabled, isTrue);
    expect(tester.widget<Switch>(find.byType(Switch)).value, isTrue);
    expect(
      tester
          .widget<DropdownButton<int>>(find.byType(DropdownButton<int>))
          .value,
      180,
    );
  });

  testWidgets('switching the timer off during a rest stops it', (tester) async {
    final host = await pumpActive(
      tester,
      preference: MemoryRestTimerPreference(isEnabled: true, seconds: 60),
    );
    await completeFirstSet(tester);
    expect(find.textContaining('Odmor: '), findsOneWidget);

    await tester.tap(find.byType(Switch));
    await tester.pumpAndSettle();

    expect(find.textContaining('Odmor: '), findsNothing);
    expect(host.preference.isEnabled, isFalse);
  });

  testWidgets('a preference that cannot be read leaves the timer off and says '
      'so', (tester) async {
    await pumpActive(
      tester,
      preference: MemoryRestTimerPreference(isEnabled: true)
        ..failsToRead = true,
    );

    expect(find.text('Postavku tajmera nije moguće učitati.'), findsOneWidget);
    expect(tester.widget<Switch>(find.byType(Switch)).value, isFalse);
    expect(tester.widget<Switch>(find.byType(Switch)).onChanged, isNotNull);
  });

  testWidgets('a preference that cannot be saved still applies and says so', (
    tester,
  ) async {
    await pumpActive(
      tester,
      preference: MemoryRestTimerPreference()..failsToWrite = true,
    );

    await tester.tap(find.byType(Switch));
    await tester.pumpAndSettle();

    expect(find.text('Postavku tajmera nije moguće sačuvati.'), findsOneWidget);
    expect(tester.widget<Switch>(find.byType(Switch)).value, isTrue);
  });

  testWidgets('weight 0 is allowed', (tester) async {
    final host = await pumpActive(tester);

    await type(tester, find.byType(TextField).at(1), '10');
    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(host.service.sentSets.single['weight'], 0);
    expect(find.text(WorkoutValidators.weightMessage), findsNothing);
  });

  testWidgets('an out of range weight shows the message with the limits', (
    tester,
  ) async {
    await pumpActive(tester);

    await type(tester, find.byType(TextField).at(0), '1001');
    await type(tester, find.byType(TextField).at(1), '8');
    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(find.text(WorkoutValidators.weightMessage), findsOneWidget);
  });

  testWidgets('a failed save keeps the typed values and can be retried', (
    tester,
  ) async {
    final host = await pumpActive(tester);
    await type(tester, find.byType(TextField).at(1), '8');

    host.service.failure = const ApiException(
      'Server nije dostupan. Provjerite vezu i pokušajte ponovo.',
    );
    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(find.textContaining('Server nije dostupan'), findsOneWidget);
    expect(find.text('8'), findsOneWidget);
    expect(tester.widget<Checkbox>(find.byType(Checkbox)).value, isFalse);

    await tester.tap(find.byType(Checkbox));
    await tester.pumpAndSettle();

    expect(tester.widget<Checkbox>(find.byType(Checkbox)).value, isTrue);
  });

  testWidgets('a plan target is shown as a range in the reps field', (
    tester,
  ) async {
    await pumpActive(
      tester,
      workout: makeWorkout(
        exercises: [
          workoutExercise(
            1,
            'Čučanj',
            targets: const [
              PlanTarget(
                order: 0,
                setType: SetTypes.normal,
                targetReps: 8,
                targetRepsMax: 12,
                targetRir: 2,
                isUnilateral: false,
              ),
            ],
          ),
        ],
      ),
    );

    expect(find.text('Plan: 8-12 ponavljanja'), findsOneWidget);
    expect(find.text('8-12'), findsOneWidget);
  });

  testWidgets('finish asks first; cancelling does nothing, confirming '
      'closes with the message', (tester) async {
    final host = await pumpActive(
      tester,
      workout: makeWorkout(
        exercises: [
          workoutExercise(1, 'Čučanj', sets: [doneSet(10)]),
        ],
      ),
    );

    await tester.tap(find.widgetWithText(FilledButton, 'Završi'));
    await tester.pumpAndSettle();
    expect(find.text('Završiti trening?'), findsOneWidget);
    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();
    expect(host.service.calls, isNot(contains('finish')));

    await tester.tap(find.widgetWithText(FilledButton, 'Završi'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Završi').last);
    await tester.pumpAndSettle();

    expect(host.service.calls, contains('finish'));
    expect(host.closed, isTrue);
    expect(host.closedWith, 'Trening je završen. Završenih serija: 1.');
  });

  testWidgets('discard asks first and then closes with the message', (
    tester,
  ) async {
    final host = await pumpActive(tester);

    await tester.tap(find.byTooltip('Odbaci trening'));
    await tester.pumpAndSettle();
    expect(find.text('Odbaciti trening?'), findsOneWidget);
    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();
    expect(host.service.calls, isNot(contains('discard')));

    await tester.tap(find.byTooltip('Odbaci trening'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Odbaci'));
    await tester.pumpAndSettle();

    expect(host.service.calls, contains('discard'));
    expect(host.closedWith, 'Trening je odbačen.');
  });

  testWidgets('the menu moves an exercise and sends the new order', (
    tester,
  ) async {
    final host = await pumpActive(
      tester,
      workout: makeWorkout(
        exercises: [workoutExercise(1, 'Čučanj'), workoutExercise(2, 'Mrtvo')],
      ),
    );

    await tester.tap(find.byTooltip('Radnje nad vježbom').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Pomjeri gore'));
    await tester.pumpAndSettle();

    expect(host.service.calls, contains('reorder 2,1'));
    final names = tester
        .widgetList<Text>(find.textContaining(RegExp('^(Čučanj|Mrtvo)\$')))
        .map((text) => text.data)
        .toList();
    expect(names, ['Mrtvo', 'Čučanj']);
  });

  testWidgets('the first exercise cannot move up and says why', (tester) async {
    await pumpActive(tester);

    await tester.tap(find.byTooltip('Radnje nad vježbom'));
    await tester.pumpAndSettle();

    expect(find.text('Pomjeri gore (već je prva u treningu)'), findsOneWidget);
  });

  testWidgets('removing an exercise asks first', (tester) async {
    final host = await pumpActive(tester);

    await tester.tap(find.byTooltip('Radnje nad vježbom'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Ukloni vježbu'));
    await tester.pumpAndSettle();
    expect(find.text('Ukloniti vježbu?'), findsOneWidget);
    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();

    expect(host.service.calls, isNot(contains('removeExercise 1')));
  });

  testWidgets('a picked exercise is added to the workout', (tester) async {
    final host = await pumpActive(tester);

    await tester.tap(find.text('Dodaj vježbu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zgibovi'));
    await tester.pumpAndSettle();

    expect(host.service.calls, contains('addExercise 5'));
    expect(find.text('Nova vježba 5'), findsOneWidget);
  });

  testWidgets('a server message on adding an exercise is shown', (
    tester,
  ) async {
    final host = await pumpActive(tester);
    await tester.tap(find.text('Dodaj vježbu'));
    await tester.pumpAndSettle();
    host.service.failure = const ApiException('Vježba je već u treningu.');

    await tester.tap(find.text('Zgibovi'));
    await tester.pumpAndSettle();

    expect(find.text('Vježba je već u treningu.'), findsOneWidget);
  });

  group('swap exercise', () {
    Future<void> openSwap(WidgetTester tester) async {
      await tester.tap(find.byTooltip('Radnje nad vježbom'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Zamijeni vježbu'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Zgibovi'));
      await tester.pumpAndSettle();
    }

    testWidgets('logged sets are counted in the confirmation and discarded', (
      tester,
    ) async {
      final host = await pumpActive(
        tester,
        workout: makeWorkout(
          exercises: [
            workoutExercise(1, 'Čučanj', sets: [doneSet(10), doneSet(11)]),
          ],
        ),
      );

      await openSwap(tester);
      expect(find.text('Zamijeniti vježbu?'), findsOneWidget);
      expect(
        find.textContaining('Upisane serije ove vježbe (2) bit će odbačene.'),
        findsOneWidget,
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Zamijeni'));
      await tester.pumpAndSettle();

      expect(host.service.calls, contains('swapExercise 1 5'));
      expect(find.text('Čučanj'), findsNothing);
      expect(find.text('Zamjena 5'), findsOneWidget);
      expect(find.text('Vježba je zamijenjena: Zgibovi.'), findsOneWidget);
    });

    testWidgets('without logged sets the text is shorter and Cancel keeps '
        'the exercise', (tester) async {
      final host = await pumpActive(tester);

      await openSwap(tester);
      expect(find.textContaining('Upisane serije'), findsNothing);
      expect(
        find.text('Čučanj bit će zamijenjena vježbom Zgibovi.'),
        findsOneWidget,
      );
      await tester.tap(find.text('Otkaži'));
      await tester.pumpAndSettle();

      expect(host.service.calls, isNot(contains('swapExercise 1 5')));
      expect(find.text('Čučanj'), findsOneWidget);
    });

    testWidgets('an exercise already in the workout is refused before the '
        'confirmation', (tester) async {
      final host = await pumpActive(
        tester,
        workout: makeWorkout(
          exercises: [
            workoutExercise(1, 'Čučanj'),
            WorkoutExercise(
              id: 2,
              exerciseId: 5,
              exerciseName: 'Zgibovi',
              muscleGroupName: 'Leđa',
              imageUrl: null,
              order: 2,
              sets: const [],
              targets: const [],
            ),
          ],
        ),
      );

      await tester.tap(find.byTooltip('Radnje nad vježbom').first);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Zamijeni vježbu'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Zgibovi').last);
      await tester.pumpAndSettle();

      expect(find.text('Vježba je već u treningu.'), findsOneWidget);
      expect(find.text('Zamijeniti vježbu?'), findsNothing);
      expect(host.service.calls.where((c) => c.startsWith('swap')), isEmpty);
    });

    testWidgets('a server message on a swap is shown', (tester) async {
      final host = await pumpActive(tester);
      host.service.failure = const ApiException('Trening je već završen.');

      await openSwap(tester);
      await tester.tap(find.widgetWithText(FilledButton, 'Zamijeni'));
      await tester.pumpAndSettle();

      expect(find.text('Trening je već završen.'), findsOneWidget);
      expect(find.text('Čučanj'), findsOneWidget);
    });
  });

  group('routine update at the finish', () {
    final withOptions = makeWorkout(
      exercises: [
        workoutExercise(1, 'Zgibovi', sets: [doneSet(10)]),
      ],
      routineUpdateOptions: const [
        RoutineUpdateOption(
          planExerciseName: 'Čučanj',
          workoutExerciseName: 'Zgibovi',
        ),
      ],
    );

    Future<void> confirmFinish(WidgetTester tester) async {
      await tester.tap(find.widgetWithText(FilledButton, 'Završi'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Završi').last);
      await tester.pumpAndSettle();
    }

    testWidgets('lists the swaps and updates the plan on the first button', (
      tester,
    ) async {
      final host = await pumpActive(tester, workout: withOptions);

      await confirmFinish(tester);
      expect(find.text('Ažurirati rutinu?'), findsOneWidget);
      expect(find.text('Čučanj → Zgibovi'), findsOneWidget);
      await tester.tap(find.text('Ažuriraj rutinu'));
      await tester.pumpAndSettle();

      expect(host.service.calls, contains('finish routine'));
      expect(
        host.closedWith,
        'Trening je završen. Završenih serija: 1. Rutina je ažurirana.',
      );
    });

    testWidgets('leaves the plan as it is on the second button', (
      tester,
    ) async {
      final host = await pumpActive(tester, workout: withOptions);

      await confirmFinish(tester);
      await tester.tap(find.text('Ostavi plan kako jeste'));
      await tester.pumpAndSettle();

      expect(host.service.calls, contains('finish'));
      expect(host.service.calls, isNot(contains('finish routine')));
      expect(host.closedWith, 'Trening je završen. Završenih serija: 1.');
    });

    testWidgets('dismissing the dialog sends nothing and keeps the workout '
        'open', (tester) async {
      final host = await pumpActive(tester, workout: withOptions);

      await confirmFinish(tester);
      await tester.tapAt(const Offset(5, 5));
      await tester.pumpAndSettle();

      expect(find.text('Ažurirati rutinu?'), findsNothing);
      expect(host.service.calls.where((c) => c.startsWith('finish')), isEmpty);
      expect(host.closed, isFalse);

      await confirmFinish(tester);
      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(host.service.calls.where((c) => c.startsWith('finish')), isEmpty);
      expect(host.closed, isFalse);
    });
  });

  testWidgets('the rest timer length can be chosen', (tester) async {
    await pumpActive(
      tester,
      preference: MemoryRestTimerPreference(isEnabled: true),
    );

    await tester.tap(find.text('90 s'));
    await tester.pumpAndSettle();
    expect(find.text('60 s'), findsOneWidget);
    expect(find.text('120 s'), findsOneWidget);
    expect(find.text('180 s'), findsOneWidget);
  });

  group('custom exercise', () {
    Future<FakeWorkoutExercises> pumpForm(WidgetTester tester) async {
      tester.view.physicalSize = const Size(800, 2400);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final exercises = FakeWorkoutExercises();
      await tester.pumpWidget(
        workoutApp(
          CustomExercisePage(
            service: exercises,
            muscleGroups: const [ReferenceOption(id: 1, name: 'Noge')],
            equipmentTypes: const [ReferenceOption(id: 2, name: 'Šipka')],
          ),
        ),
      );
      return exercises;
    }

    testWidgets('empty input shows the messages under the fields', (
      tester,
    ) async {
      final exercises = await pumpForm(tester);

      await tester.tap(find.text('Dodaj vježbu'));
      await tester.pumpAndSettle();

      expect(find.text(ExerciseValidators.nameRequiredMessage), findsOneWidget);
      expect(find.text(ExerciseValidators.muscleGroupMessage), findsOneWidget);
      expect(
        find.text(ExerciseValidators.equipmentTypeMessage),
        findsOneWidget,
      );
      expect(exercises.created, isEmpty);
    });

    testWidgets('a duplicate name (409) is shown under the name field', (
      tester,
    ) async {
      final exercises = await pumpForm(tester);
      exercises.createFailure = const ApiException(
        'Već imate vlastitu vježbu s tim nazivom.',
        statusCode: 409,
        fieldErrors: {
          'name': ['Već imate vlastitu vježbu s tim nazivom.'],
        },
      );

      await tester.enterText(find.byType(TextFormField).first, 'Moja vježba');
      await tester.tap(find.byType(DropdownButtonFormField<int>).first);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Noge').last);
      await tester.pumpAndSettle();
      await tester.tap(find.byType(DropdownButtonFormField<int>).last);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Šipka').last);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Dodaj vježbu'));
      await tester.pumpAndSettle();

      expect(
        find.text('Već imate vlastitu vježbu s tim nazivom.'),
        findsOneWidget,
      );
    });
  });

  group('start page', () {
    Future<FakeWorkoutService> pumpStart(
      WidgetTester tester, {
      required FakeBoughtPlans bought,
      required FakeOwnPlans own,
    }) async {
      final service = FakeWorkoutService();
      await tester.pumpWidget(
        workoutApp(
          WorkoutStartPage(
            service: service,
            clientPlans: bought,
            personalPlans: own,
          ),
        ),
      );
      await tester.pumpAndSettle();
      return service;
    }

    ClientPlanListItem confirmed() => ClientPlanListItem(
      id: 7,
      planName: 'Snaga 5x5',
      trainerName: 'Amar Test',
      clientName: 'Lejla Test',
      status: ClientPlanStatuses.confirmed,
      isPaid: true,
      amount: 29.9,
      refundedAmount: 0,
      createdAt: DateTime.utc(2026, 12, 1, 8),
      startDate: DateTime(2026, 12, 1),
      endDate: DateTime(2027, 1, 1),
    );

    testWidgets('both sections explain when there is nothing to start from', (
      tester,
    ) async {
      await pumpStart(tester, bought: FakeBoughtPlans(), own: FakeOwnPlans());

      expect(find.text('Kupljeni planovi'), findsOneWidget);
      expect(find.textContaining('Nemate potvrđen plan'), findsOneWidget);
      expect(find.text('Vlastiti planovi'), findsOneWidget);
      expect(find.textContaining('Nemate vlastiti plan'), findsOneWidget);
      expect(find.text('Prazan trening'), findsOneWidget);
    });

    testWidgets('a bought plan lists its workouts and starts from one', (
      tester,
    ) async {
      final service = await pumpStart(
        tester,
        bought: FakeBoughtPlans(
          plans: [confirmed()],
          workouts: const [
            ClientPlanWorkout(id: 41, name: 'Dan A', exerciseCount: 4),
          ],
        ),
        own: FakeOwnPlans(),
      );

      await tester.tap(find.text('Snaga 5x5'));
      await tester.pumpAndSettle();
      expect(find.text('Broj vježbi: 4'), findsOneWidget);
      await tester.tap(find.text('Dan A'));
      await tester.pumpAndSettle();

      expect(service.calls, ['start 41']);
    });

    testWidgets('an own plan starts from its workout', (tester) async {
      final service = await pumpStart(
        tester,
        bought: FakeBoughtPlans(),
        own: FakeOwnPlans(
          plans: [
            PersonalPlanListItem(
              id: 3,
              name: 'Vlastiti',
              splitTypeName: 'Full body',
              workoutCount: 1,
              createdAt: DateTime.utc(2026, 12, 3),
            ),
          ],
        ),
      );

      await tester.tap(find.text('Vlastiti').first);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Gornji dio'));
      await tester.pumpAndSettle();

      expect(service.calls, ['start 31']);
    });
  });

  group('home card', () {
    Future<FakeWorkoutService> pumpHome(
      WidgetTester tester,
      Workout? active,
    ) async {
      tester.view.physicalSize = const Size(800, 2400);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final service = FakeWorkoutService(current: active);
      await tester.pumpWidget(
        workoutApp(
          Scaffold(
            body: ClientHomeScreen(
              user: const User(
                username: 'client',
                email: 'c@example.com',
                firstName: 'Emir',
                lastName: 'Softić',
                role: AppRoles.client,
              ),
              news: _NoNews(),
              activeWorkout: ActiveWorkoutController(service),
              clientPlans: FakeBoughtPlans(),
              personalPlans: FakeOwnPlans(),
              exercises: FakeWorkoutExercises(),
              muscleGroups: FakeOptions(),
              equipmentTypes: FakeOptions(),
              health: FakeHealthService(),
              progress: FakeProgressService(),
              recommendations: FakeRecommendationService(),
              onEditProfile: () async {},
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();
      return service;
    }

    testWidgets('without an active workout it offers to start one', (
      tester,
    ) async {
      await pumpHome(tester, null);

      expect(find.text('Započni trening'), findsOneWidget);
      expect(find.text('Nastavi trening'), findsNothing);
    });

    testWidgets('with an active workout it offers to resume it', (
      tester,
    ) async {
      await pumpHome(tester, makeWorkout());

      expect(find.text('Nastavi trening'), findsOneWidget);
      await tester.tap(find.text('Nastavi trening'));
      await tester.pumpAndSettle();

      expect(find.text('Čučanj'), findsOneWidget);
    });
  });
}

class _NoNews extends NewsService {
  _NoNews() : super(workoutClient);

  @override
  Future<PagedResult<NewsListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async => PagedResult(
    items: const [],
    page: page,
    pageSize: pageSize,
    totalCount: 0,
    totalPages: 1,
  );
}
