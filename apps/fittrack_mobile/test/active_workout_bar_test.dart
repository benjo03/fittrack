import 'dart:async';
import 'dart:convert';

import 'package:fittrack_mobile/app.dart';
import 'package:fittrack_mobile/screens/active_workout_page.dart';
import 'package:fittrack_mobile/widgets/active_workout_bar.dart';
import 'package:fittrack_mobile/workout/active_workout_controller.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
// The server is faked below the real services, with the http client types that
// the shared package already depends on.
// ignore: depend_on_referenced_packages
import 'package:http/http.dart' as http;
// ignore: depend_on_referenced_packages
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'app_test.dart'
    show FakeAccountService, FakeAuthService, MemoryTokenStorage, user;
import 'workout_fakes.dart';

Map<String, dynamic> _set(int id, {int? minute, String type = 'Normal'}) => {
  'id': id,
  'order': id,
  'setType': type,
  'weightKg': 60,
  'reps': 8,
  'completedAt': minute == null
      ? null
      : DateTime.utc(2026, 12, 24, 10, minute).toIso8601String(),
};

Map<String, dynamic> _exercise(
  int id,
  String name, [
  List<Map<String, dynamic>> sets = const [],
]) => {
  'id': id,
  'exerciseId': id + 100,
  'exerciseName': name,
  'muscleGroupName': 'Noge',
  'order': id,
  'sets': sets,
  'targets': <Object>[],
};

Map<String, dynamic> _workout({
  List<Map<String, dynamic>>? exercises,
  Duration age = const Duration(minutes: 5),
  bool isForgotten = false,
}) => {
  'id': 5,
  'name': 'Noge',
  'status': 'InProgress',
  'startedAt': DateTime.now().toUtc().subtract(age).toIso8601String(),
  'exercises': exercises ?? [_exercise(1, 'Čučanj')],
  'isForgotten': isForgotten,
};

/// The calls of the workout; every other call fails as not found.
class _Server {
  Map<String, dynamic>? active;
  final requests = <String>[];

  /// While set, reading the active workout waits for it.
  Completer<void>? gate;
  String? activeFailure;

  int count(String request) => requests.where((r) => r == request).length;

  Future<http.Response> handle(http.Request request) async {
    final path = request.url.path;
    requests.add('${request.method} $path');
    if (path == '/workouts/active') {
      final answer = active;
      await gate?.future;
      final failure = activeFailure;
      if (failure != null) {
        return _json({'detail': failure}, 500);
      }
      return answer == null ? http.Response('', 204) : _json(answer);
    }
    if (request.method == 'DELETE' && path.endsWith('/complete')) {
      final setId = int.parse(request.url.pathSegments.reversed.elementAt(1));
      for (final exercise in active!['exercises'] as List) {
        for (final set in (exercise as Map)['sets'] as List) {
          if ((set as Map)['id'] == setId) {
            set['completedAt'] = null;
          }
        }
      }
      return _json(active!);
    }
    if (path == '/workouts' && request.method == 'POST') {
      return _json(active = _workout(exercises: []), 201);
    }
    if (path.endsWith('/discard') || path.endsWith('/finish')) {
      final closed = active!;
      active = null;
      return _json(closed);
    }
    if (path.startsWith('/client-plans') ||
        path.startsWith('/personal-plans')) {
      return _json({
        'items': <Object>[],
        'page': 1,
        'pageSize': 100,
        'totalCount': 0,
        'totalPages': 0,
      });
    }
    return _json({'detail': 'Nije pronađeno.'}, 404);
  }

  static http.Response _json(Object body, [int status = 200]) =>
      http.Response.bytes(
        utf8.encode(jsonEncode(body)),
        status,
        headers: {'content-type': 'application/json; charset=utf-8'},
      );
}

class _App {
  _App({Map<String, dynamic>? active, String role = AppRoles.client}) {
    server.active = active;
    auth.signedInUser = user(role);
  }

  final server = _Server();
  final auth = FakeAuthService();
  late final client = ApiClient(
    baseUrl: 'http://api.test',
    httpClient: MockClient(server.handle),
  );
  late final session = SessionController(
    client: client,
    authService: auth,
    storage: MemoryTokenStorage('saved'),
    allowedRoles: const {AppRoles.trainer, AppRoles.client},
    roleRefusedMessage: mobileRolesMessage,
  );

  Future<void> pump(WidgetTester tester) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.625;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      FitTrackMobileApp(
        session: session,
        accounts: FakeAccountService(),
        client: client,
      ),
    );
    await session.restore();
    await tester.pumpAndSettle();
  }
}

final _bar = find.descendant(
  of: find.byType(ActiveWorkoutBar),
  matching: find.byType(InkWell),
);

Finder _inBar(String text) =>
    find.descendant(of: _bar, matching: find.text(text));

String _barTime(WidgetTester tester) => tester
    .widget<Text>(
      find.descendant(of: _bar, matching: find.textContaining('Trening · ')),
    )
    .data!;

Future<void> _tap(WidgetTester tester, Finder finder) async {
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

/// Runs [body] and hands it the one-second timers that are still running.
Future<void> _trackingTimers(
  Future<void> Function(int Function() running) body,
) {
  final timers = <Timer>[];
  return runZoned(
    () => body(() => timers.where((timer) => timer.isActive).length),
    zoneSpecification: ZoneSpecification(
      createPeriodicTimer: (self, parent, zone, period, callback) {
        final timer = parent.createPeriodicTimer(zone, period, callback);
        if (period == const Duration(seconds: 1)) {
          timers.add(timer);
        }
        return timer;
      },
    ),
  );
}

Future<void> _moveTo(
  WidgetTester tester,
  List<AppLifecycleState> states,
) async {
  for (final state in states) {
    tester.binding.handleAppLifecycleStateChanged(state);
  }
  await tester.pumpAndSettle();
}

Future<void> _toBackground(WidgetTester tester) => _moveTo(tester, const [
  AppLifecycleState.inactive,
  AppLifecycleState.hidden,
  AppLifecycleState.paused,
]);

Future<void> _toForeground(WidgetTester tester) => _moveTo(tester, const [
  AppLifecycleState.hidden,
  AppLifecycleState.inactive,
  AppLifecycleState.resumed,
]);

void main() {
  testWidgets('the bar is on every client tab', (tester) async {
    await _App(active: _workout()).pump(tester);

    for (final tab in ['Početna', 'Planovi', 'Moji planovi', 'Nalog']) {
      await _tap(
        tester,
        find.descendant(
          of: find.byType(NavigationBar),
          matching: find.text(tab),
        ),
      );

      expect(_inBar('Čučanj'), findsOneWidget, reason: tab);
      expect(_barTime(tester), startsWith('Trening · 0:05:'), reason: tab);
    }
  });

  testWidgets('without an active workout there is no bar', (tester) async {
    await _App().pump(tester);

    expect(_bar, findsNothing);
  });

  testWidgets('a trainer has no bar and no workout is read', (tester) async {
    final app = _App(active: _workout(), role: AppRoles.trainer);
    await app.pump(tester);

    expect(_bar, findsNothing);
    expect(app.server.count('GET /workouts/active'), 0);
  });

  testWidgets('the dot has the primary color', (tester) async {
    await _App(active: _workout()).pump(tester);

    final dot = tester.widget<Container>(
      find.descendant(of: _bar, matching: find.byType(Container)),
    );

    expect(
      (dot.decoration! as BoxDecoration).color,
      Theme.of(tester.element(_bar)).colorScheme.primary,
    );
  });

  group('current exercise', () {
    Future<void> expectShown(
      WidgetTester tester,
      List<Map<String, dynamic>> exercises,
      String name,
    ) async {
      await _App(active: _workout(exercises: exercises)).pump(tester);

      expect(_inBar(name), findsOneWidget);
    }

    testWidgets('the latest completed set wins', (tester) async {
      await expectShown(tester, [
        _exercise(1, 'Čučanj', [_set(1, minute: 1)]),
        _exercise(2, 'Potisak', [_set(2, minute: 9)]),
        _exercise(3, 'Veslanje', [_set(3, minute: 5)]),
      ], 'Potisak');
    });

    testWidgets('the first one when no set is completed', (tester) async {
      await expectShown(tester, [
        _exercise(1, 'Čučanj', [_set(1)]),
        _exercise(2, 'Potisak'),
      ], 'Čučanj');
    });

    testWidgets('a warm-up set counts', (tester) async {
      await expectShown(tester, [
        _exercise(1, 'Čučanj', [_set(1, minute: 1)]),
        _exercise(2, 'Potisak', [_set(2, minute: 2, type: 'WarmUp')]),
      ], 'Potisak');
    });

    testWidgets('a workout without exercises says so', (tester) async {
      await expectShown(tester, const [], 'Još nema vježbi');
    });
  });

  testWidgets('a start in the future of the phone shows zero', (tester) async {
    await _App(active: _workout(age: const Duration(minutes: -5))).pump(tester);

    expect(_barTime(tester), 'Trening · 0:00:00');
  });

  testWidgets('the time updates every second', (tester) async {
    await _App(active: _workout()).pump(tester);
    final before = _barTime(tester);

    // The elapsed time comes from the real clock.
    await tester.runAsync(
      () => Future<void>.delayed(const Duration(milliseconds: 1100)),
    );
    await tester.pump(const Duration(seconds: 1));

    expect(_barTime(tester), isNot(before));
  });

  testWidgets('a tap reads the workout again and opens it once', (
    tester,
  ) async {
    final app = _App(active: _workout());
    await app.pump(tester);
    final reads = app.server.count('GET /workouts/active');
    app.server.gate = Completer<void>();

    await tester.tap(_bar);
    await tester.pump();
    expect(find.byTooltip('Trening se učitava.'), findsWidgets);
    await tester.tap(_bar);
    app.server.gate!.complete();
    app.server.gate = null;
    await tester.pumpAndSettle();

    expect(app.server.count('GET /workouts/active'), reads + 1);
    expect(find.byType(ActiveWorkoutPage), findsOneWidget);
    expect(_bar, findsNothing);
  });

  testWidgets('a forgotten workout asks what to do with it', (tester) async {
    final app = _App(active: _workout());
    await app.pump(tester);
    app.server.active = _workout(isForgotten: true);

    await _tap(tester, _bar);

    expect(find.text('Zaboravljen trening'), findsOneWidget);
  });

  testWidgets('a failed open shows the server message', (tester) async {
    final app = _App(active: _workout());
    await app.pump(tester);
    app.server.activeFailure = 'Server nije dostupan.';

    await _tap(tester, _bar);

    expect(find.text('Server nije dostupan.'), findsWidgets);
    expect(find.byType(ActiveWorkoutPage), findsNothing);
    expect(_inBar('Čučanj'), findsOneWidget);
  });

  testWidgets('unticking the latest set moves the current exercise back', (
    tester,
  ) async {
    final app = _App(
      active: _workout(
        exercises: [
          _exercise(1, 'Čučanj', [_set(1, minute: 1)]),
          _exercise(2, 'Potisak', [_set(2, minute: 9)]),
        ],
      ),
    );
    await app.pump(tester);
    expect(_inBar('Potisak'), findsOneWidget);

    await _tap(tester, _bar);
    await _tap(tester, find.byType(Checkbox).at(1));
    await _tap(tester, find.byTooltip('Nazad'));

    expect(_inBar('Čučanj'), findsOneWidget);
  });

  testWidgets('returning from the workout page reads it again', (tester) async {
    final app = _App(active: _workout());
    await app.pump(tester);
    await _tap(tester, _bar);
    final recommendations = app.server.count('GET /recommendations/current');
    app.server.active = _workout(exercises: [_exercise(2, 'Potisak')]);

    await _tap(tester, find.byTooltip('Nazad'));

    expect(_inBar('Potisak'), findsOneWidget);
    expect(
      app.server.count('GET /recommendations/current'),
      recommendations + 1,
    );
  });

  testWidgets('a workout started from the card shows the bar', (tester) async {
    await _App().pump(tester);

    await _tap(tester, find.text('Započni trening'));
    await _tap(tester, find.text('Prazan trening'));
    expect(find.byType(ActiveWorkoutPage), findsOneWidget);
    await _tap(tester, find.byTooltip('Nazad'));

    expect(_inBar('Još nema vježbi'), findsOneWidget);
  });

  testWidgets('a discarded workout removes the bar', (tester) async {
    final app = _App(active: _workout());
    await app.pump(tester);
    await _tap(tester, _bar);

    await _tap(tester, find.byTooltip('Odbaci trening'));
    await _tap(tester, find.text('Odbaci'));

    expect(find.byType(ActiveWorkoutPage), findsNothing);
    expect(_bar, findsNothing);
  });

  testWidgets('a finished workout removes the bar', (tester) async {
    final app = _App(
      active: _workout(
        exercises: [
          _exercise(1, 'Čučanj', [_set(1, minute: 1)]),
        ],
      ),
    );
    await app.pump(tester);
    await _tap(tester, _bar);

    await _tap(tester, find.widgetWithText(FilledButton, 'Završi'));
    await _tap(tester, find.widgetWithText(FilledButton, 'Završi').last);

    expect(find.byType(ActiveWorkoutPage), findsNothing);
    expect(_bar, findsNothing);
  });

  testWidgets('the timer stops in the background and the app reads again on '
      'return', (tester) async {
    await _trackingTimers((running) async {
      final app = _App(active: _workout());
      await app.pump(tester);
      expect(running(), 1);
      final reads = app.server.count('GET /workouts/active');

      await _toBackground(tester);
      expect(running(), 0);

      await _toForeground(tester);
      expect(running(), 1);
      expect(app.server.count('GET /workouts/active'), reads + 1);
    });
  });

  testWidgets('the timer stops while another page covers the bar', (
    tester,
  ) async {
    await _trackingTimers((running) async {
      await _App(active: _workout()).pump(tester);
      final navigator = tester.state<NavigatorState>(find.byType(Navigator));

      unawaited(
        navigator.push(
          MaterialPageRoute<void>(builder: (_) => const Scaffold()),
        ),
      );
      await tester.pumpAndSettle();
      expect(running(), 0);

      navigator.pop();
      await tester.pumpAndSettle();
      expect(running(), 1);
    });
  });

  testWidgets('the timer stops when the bar is hidden', (tester) async {
    await _trackingTimers((running) async {
      final app = _App(active: _workout());
      await app.pump(tester);
      app.server.active = null;

      await _toBackground(tester);
      await _toForeground(tester);

      expect(_bar, findsNothing);
      expect(running(), 0);
    });
  });

  testWidgets('signing out clears the bar and stops its timer', (tester) async {
    await _trackingTimers((running) async {
      final app = _App(active: _workout());
      await app.pump(tester);

      await app.session.logout();
      await tester.pumpAndSettle();

      expect(find.text('Prijavi se'), findsOneWidget);
      expect(_bar, findsNothing);
      expect(running(), 0);
    });
  });

  group('controller', () {
    test('an older answer does not replace a newer state', () async {
      final server = _Server()
        ..active = _workout()
        ..gate = Completer<void>();
      final controller = ActiveWorkoutController(
        WorkoutService(
          ApiClient(
            baseUrl: 'http://api.test',
            httpClient: MockClient(server.handle),
          ),
        ),
      );

      final pending = controller.refresh();
      await Future<void>.delayed(Duration.zero);
      controller.replace(null);
      server.gate!.complete();
      await pending;

      expect(controller.active, isNull);
      expect(controller.isLoading, isFalse);
      controller.dispose();
    });

    test('an answer after dispose is ignored', () async {
      final service = FakeWorkoutService(current: makeWorkout());
      final controller = ActiveWorkoutController(service);

      final pending = controller.refresh();
      controller.dispose();

      await expectLater(pending, completes);
    });

    test('a failed refresh keeps the last known workout', () async {
      final service = FakeWorkoutService(current: makeWorkout());
      final controller = ActiveWorkoutController(service);
      await controller.refresh();
      service.failure = const ApiException('Greška.');

      await controller.refresh();

      expect(controller.active, isNotNull);
      expect(controller.error, 'Greška.');
      controller.dispose();
    });
  });
}
