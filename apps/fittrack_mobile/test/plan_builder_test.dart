import 'dart:async';
import 'dart:typed_data';

import 'package:fittrack_mobile/screens/plan_editor_page.dart';
import 'package:fittrack_mobile/screens/trainer_plans_screen.dart';
import 'package:fittrack_mobile/widgets/plan_exercise_card.dart';
import 'package:fittrack_mobile/widgets/plan_item_toolbar.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

final client = ApiClient(baseUrl: 'http://api.test');

class MemoryTokenStorage implements TokenStorage {
  @override
  Future<String?> read() async => 'token';

  @override
  Future<void> write(String value) async {}

  @override
  Future<void> clear() async {}
}

class FakeAuthService implements AuthService {
  FakeAuthService(this.verification);

  final String verification;

  @override
  Future<AuthResponse> login(String username, String password) =>
      throw UnimplementedError();

  @override
  Future<User> currentUser() async => User(
    username: 'trener',
    email: 'trener@fittrack.test',
    firstName: 'Tarik',
    lastName: 'Trener',
    role: AppRoles.trainer,
    trainerVerificationStatus: verification,
  );

  @override
  Future<void> logout() async {}
}

PlanListItem listItem(
  int id,
  String name, {
  bool isPublished = false,
  int activeClients = 0,
}) => PlanListItem(
  id: id,
  name: name,
  splitTypeName: 'Push Pull Legs',
  durationWeeks: 8,
  price: 19.5,
  isPublished: isPublished,
  workoutCount: 3,
  activeClientCount: activeClients,
);

class FakePlanService extends PlanService {
  FakePlanService() : super(client);

  final items = [
    listItem(2, 'Plan za snagu', isPublished: true),
    listItem(1, 'Plan za masu', activeClients: 2),
  ];
  final searches = <String>[];
  final sent = <Map<String, dynamic>>[];
  final published = <int>[];
  final unpublished = <int>[];
  final deleted = <int>[];
  ApiException? publishFailure;
  Completer<void>? saveGate;
  PlanDraft? existing;

  @override
  Future<PagedResult<PlanListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    searches.add(search);
    final found = items.where((item) => item.name.contains(search)).toList();
    return PagedResult(
      items: found,
      page: page,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<PlanDraft> get(int id) async => existing!;

  @override
  Future<PlanDraft> create(PlanDraft plan) async {
    await saveGate?.future;
    sent.add(plan.toJson());
    return PlanDraft(id: 9, name: plan.name);
  }

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async {
    sent.add(plan.toJson());
    return PlanDraft(id: id, name: plan.name);
  }

  @override
  Future<void> publish(int id) async {
    final failure = publishFailure;
    if (failure != null) {
      throw failure;
    }
    published.add(id);
  }

  @override
  Future<void> unpublish(int id) async => unpublished.add(id);

  @override
  Future<void> delete(int id) async => deleted.add(id);
}

Exercise exercise(int id, String name) => Exercise(
  id: id,
  name: name,
  muscleGroupId: 1,
  muscleGroupName: 'Noge',
  equipmentTypeId: 1,
  equipmentTypeName: 'Šipka',
  description: null,
  imageUrl: null,
  isCustom: false,
  canEdit: false,
  planUsageCount: 0,
);

class FakeExerciseService extends ExerciseService {
  FakeExerciseService() : super(client);

  @override
  Future<PagedResult<Exercise>> list({
    required int page,
    required int pageSize,
    ExerciseFilter filter = const ExerciseFilter(),
  }) async {
    final items = [
      exercise(5, 'Čučanj'),
      exercise(6, 'Mrtvo dizanje'),
    ].where((item) => item.name.contains(filter.search)).toList();
    return PagedResult(
      items: items,
      page: page,
      pageSize: pageSize,
      totalCount: items.length,
      totalPages: 1,
    );
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

class FakeReferenceData extends ReferenceDataService {
  FakeReferenceData(this.options) : super(client, '/x');

  final List<ReferenceOption> options;

  @override
  Future<List<ReferenceOption>> listAll() async => options;
}

const splitTypes = [
  ReferenceOption(id: 1, name: 'Push Pull Legs'),
  ReferenceOption(id: 2, name: 'Full body'),
];

Future<void> setUpScreen(WidgetTester tester) async {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
}

Future<void> pumpPlansScreen(
  WidgetTester tester, {
  required FakePlanService plans,
  String verification = TrainerVerificationStatuses.verified,
  List<ReferenceOption> options = splitTypes,
}) async {
  await setUpScreen(tester);
  final session = SessionController(
    client: client,
    authService: FakeAuthService(verification),
    storage: MemoryTokenStorage(),
    allowedRoles: const {AppRoles.trainer},
    roleRefusedMessage: 'x',
  );
  await session.restore();
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: TrainerPlansScreen(
          session: session,
          plans: plans,
          exercises: FakeExerciseService(),
          splitTypes: FakeReferenceData(options),
          muscleGroups: FakeReferenceData(const [
            ReferenceOption(id: 1, name: 'Noge'),
          ]),
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> pumpEditor(
  WidgetTester tester, {
  required PlanStore plans,
  int? planId,
}) async {
  await setUpScreen(tester);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      home: Builder(
        builder: (context) => Scaffold(
          body: Center(
            child: FilledButton(
              onPressed: () => Navigator.of(context).push(
                MaterialPageRoute<void>(
                  builder: (_) => PlanEditorPage(
                    plans: plans,
                    exercises: FakeExerciseService(),
                    splitTypes: splitTypes,
                    muscleGroups: const [ReferenceOption(id: 1, name: 'Noge')],
                    planId: planId,
                  ),
                ),
              ),
              child: const Text('Otvori'),
            ),
          ),
        ),
      ),
    ),
  );
  await tester.tap(find.text('Otvori'));
  await tester.pumpAndSettle();
}

Future<void> tap(WidgetTester tester, Finder finder) async {
  if (finder.evaluate().isEmpty) {
    await tester.scrollUntilVisible(
      finder,
      300,
      scrollable: find.byType(Scrollable).first,
    );
  }
  await tester.ensureVisible(finder.first);
  await tester.pumpAndSettle();
  await tester.tap(finder.first);
  await tester.pumpAndSettle();
}

Future<void> tapText(WidgetTester tester, String text) =>
    tap(tester, find.text(text));

/// A menu opens on top of the page, so its items need no scrolling.
Future<void> tapMenuItem(WidgetTester tester, String text) async {
  await tester.tap(find.text(text));
  await tester.pumpAndSettle();
}

Future<void> enter(WidgetTester tester, String label, String value) async {
  await tester.enterText(find.widgetWithText(TextFormField, label), value);
  await tester.pump();
}

IconButton iconButton(WidgetTester tester, String tooltip) => tester.widget(
  find.ancestor(
    of: find.byIcon(
      tooltip == 'Nazad'
          ? Icons.arrow_back
          : tooltip == 'Zatvori'
          ? Icons.close
          : Icons.delete_outline,
    ),
    matching: find.byType(IconButton),
  ),
);

Future<void> fillBasicTab(WidgetTester tester) async {
  await enter(tester, 'Naziv plana', '  Novi plan ');
  await tap(tester, find.byType(DropdownButtonFormField<int>));
  await tapText(tester, 'Full body');
  await enter(tester, 'Trajanje (sedmice)', '6');
  await enter(tester, 'Cijena', '9,99');
}

Future<void> addExercise(WidgetTester tester, [String name = 'Čučanj']) async {
  await tapText(tester, 'Dodaj vježbu');
  await tapText(tester, name);
}

Future<void> fillValidPlan(WidgetTester tester) async {
  await fillBasicTab(tester);
  await tapText(tester, 'Treninzi');
  await enter(tester, 'Naziv treninga', 'Dan A');
  await addExercise(tester);
}

Finder badgeCount(String count) =>
    find.descendant(of: find.byType(Badge), matching: find.text(count));

Finder setField(int index) => find.descendant(
  of: find.byType(CompactNumberField).at(index),
  matching: find.byType(EditableText),
);

void main() {
  group('plan list', () {
    testWidgets('lists plans and searches by name', (tester) async {
      final plans = FakePlanService();
      await pumpPlansScreen(tester, plans: plans);

      expect(find.text('Plan za snagu'), findsOneWidget);
      expect(find.text('Plan za masu'), findsOneWidget);
      expect(find.textContaining('Cijena: 19,50'), findsNWidgets(2));

      await tester.enterText(find.byType(TextField).first, 'masu');
      await tester.pump(const Duration(milliseconds: 400));
      await tester.pumpAndSettle();

      expect(plans.searches.last, 'masu');
      expect(find.text('Plan za snagu'), findsNothing);
    });

    testWidgets('a pending trainer cannot add a plan and sees why', (
      tester,
    ) async {
      await pumpPlansScreen(
        tester,
        plans: FakePlanService(),
        verification: TrainerVerificationStatuses.pending,
      );

      final button = tester.widget<OutlinedButton>(
        find.widgetWithText(OutlinedButton, 'Novi plan'),
      );
      expect(button.onPressed, isNull);
      expect(
        find.text(
          'Planove možete kreirati nakon što administrator verifikuje vaš nalog.',
        ),
        findsOneWidget,
      );
    });

    testWidgets('a rejected trainer gets the rejection reason', (tester) async {
      await pumpPlansScreen(
        tester,
        plans: FakePlanService(),
        verification: TrainerVerificationStatuses.rejected,
      );

      expect(
        find.text(
          'Verifikacija vašeg naloga je odbijena, pa ne možete kreirati planove.',
        ),
        findsOneWidget,
      );
    });

    testWidgets('without split types a plan cannot be added', (tester) async {
      await pumpPlansScreen(tester, plans: FakePlanService(), options: []);

      expect(
        find.text('Administrator još nije dodao nijednu vrstu splita.'),
        findsOneWidget,
      );
    });

    testWidgets('the publish switch calls the API and says so', (tester) async {
      final plans = FakePlanService();
      await pumpPlansScreen(tester, plans: plans);

      await tap(tester, find.byType(Switch).last);

      expect(plans.published, [1]);
      expect(
        find.text('Plan „Plan za masu” je objavljen i vidljiv klijentima.'),
        findsOneWidget,
      );
    });

    testWidgets('a refused publish shows the server message', (tester) async {
      final plans = FakePlanService()
        ..publishFailure = const ApiException(
          'Samo verifikovani treneri mogu objavljivati planove.',
          statusCode: 403,
        );
      await pumpPlansScreen(tester, plans: plans);

      await tap(tester, find.byType(Switch).last);

      expect(
        find.text('Samo verifikovani treneri mogu objavljivati planove.'),
        findsOneWidget,
      );
    });

    testWidgets('a plan with active clients cannot be deleted', (tester) async {
      await pumpPlansScreen(tester, plans: FakePlanService());

      expect(
        find.textContaining('Brisanje nije moguće: plan ima aktivne klijente'),
        findsOneWidget,
      );
    });

    testWidgets('deleting asks first and then removes the plan', (
      tester,
    ) async {
      final plans = FakePlanService();
      await pumpPlansScreen(tester, plans: plans);

      await tap(tester, find.byIcon(Icons.delete_outline).first);
      expect(
        find.text('Da li ste sigurni da želite obrisati plan „Plan za snagu”?'),
        findsOneWidget,
      );
      await tapText(tester, 'Otkaži');
      expect(plans.deleted, isEmpty);

      await tap(tester, find.byIcon(Icons.delete_outline).first);
      await tapText(tester, 'Obriši');

      expect(plans.deleted, [2]);
      expect(find.text('Plan za snagu'), findsNothing);
      expect(find.text('Plan „Plan za snagu” je obrisan.'), findsOneWidget);
    });
  });

  group('plan editor', () {
    testWidgets(
      'an empty plan marks both tabs and tells where the first error is',
      (tester) async {
        await pumpEditor(tester, plans: FakePlanService());

        await tapText(tester, 'Sačuvaj plan');

        expect(badgeCount('4'), findsOneWidget, reason: 'Osnovno');
        expect(badgeCount('2'), findsOneWidget, reason: 'Treninzi');
        expect(find.text(PlanValidators.nameMessage), findsOneWidget);
        expect(find.text(PlanValidators.splitTypeMessage), findsOneWidget);
        expect(find.text(PlanValidators.weeksMessage), findsOneWidget);
        expect(find.text(PlanValidators.priceMessage), findsOneWidget);
        expect(find.textContaining('Ima grešaka (6).'), findsOneWidget);

        await tapText(tester, 'Treninzi');
        expect(find.text(PlanValidators.workoutNameMessage), findsOneWidget);
        expect(find.text(PlanValidators.exercisesMessage), findsOneWidget);
      },
    );

    testWidgets('an error on the workouts tab jumps there from the basic tab', (
      tester,
    ) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillBasicTab(tester);

      await tapText(tester, 'Sačuvaj plan');

      expect(find.text(PlanValidators.workoutNameMessage), findsOneWidget);
      expect(find.text(PlanValidators.exercisesMessage), findsOneWidget);
      expect(find.text(PlanValidators.nameMessage), findsNothing);
      expect(
        find.textContaining(
          'Trening 1: Naziv treninga mora imati 2 do 100 znakova.',
        ),
        findsOneWidget,
      );
      expect(plans.sent, isEmpty);
    });

    testWidgets('a valid plan can be saved from the workouts tab', (
      tester,
    ) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);

      await fillValidPlan(tester);
      await tapText(tester, 'Sačuvaj plan');

      expect(plans.sent, hasLength(1));
      final body = plans.sent.single;
      expect(body['name'], 'Novi plan');
      expect(body['splitTypeId'], 2);
      expect(body['durationWeeks'], 6);
      expect(body['price'], 9.99);
      final workout = (body['workouts'] as List).single as Map;
      expect(workout['name'], 'Dan A');
      final exercise = (workout['exercises'] as List).single as Map;
      expect(exercise['exerciseId'], 5);
      final set = (exercise['sets'] as List).single as Map;
      expect(set['targetReps'], 10);
      expect(set['targetRepsMax'], isNull);
      expect(set['setType'], SetTypes.normal);
      expect(set['isUnilateral'], isFalse);
      expect(find.text('Novi plan'), findsNothing, reason: 'the page closed');
    });

    testWidgets('a valid plan can be saved from the basic tab', (tester) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);

      await tapText(tester, 'Osnovno');
      await tapText(tester, 'Sačuvaj plan');

      expect(plans.sent, hasLength(1));
    });

    testWidgets('a price with three decimals is refused', (tester) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);
      await tapText(tester, 'Osnovno');
      await enter(tester, 'Cijena', '9,999');

      await tapText(tester, 'Sačuvaj plan');

      expect(find.text(PlanValidators.priceDecimalsMessage), findsWidgets);
      expect(plans.sent, isEmpty);
    });

    testWidgets('a rep range is sent and a range below the start is refused', (
      tester,
    ) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);

      await tester.enterText(setField(1), '8');
      await tester.pump();
      await tapText(tester, 'Sačuvaj plan');
      expect(find.text(PlanValidators.repsRangeMessage), findsOneWidget);
      expect(
        find.textContaining('Trening 1, vježba 1, serija 1:'),
        findsOneWidget,
      );
      expect(plans.sent, isEmpty);

      await tester.enterText(setField(1), '12');
      await tester.pump();
      await tapText(tester, 'Sačuvaj plan');

      final workout = (plans.sent.single['workouts'] as List).single as Map;
      final set =
          ((workout['exercises'] as List).single as Map)['sets'] as List;
      expect((set.single as Map)['targetReps'], 10);
      expect((set.single as Map)['targetRepsMax'], 12);
    });

    testWidgets('workouts stop at the limit with the reason shown', (
      tester,
    ) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');

      for (var i = 1; i < PlanLimits.maxWorkouts; i++) {
        await tapText(tester, 'Dodaj trening');
      }

      await tester.scrollUntilVisible(
        find.text('Dodaj trening'),
        300,
        scrollable: find.byType(Scrollable).first,
      );
      final button = tester.widget<OutlinedButton>(
        find.widgetWithText(OutlinedButton, 'Dodaj trening'),
      );
      expect(button.onPressed, isNull);
      expect(find.text('Plan može imati najviše 7 treninga.'), findsOneWidget);
    });

    testWidgets('sets stop at the limit with the reason shown', (tester) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');
      await addExercise(tester);

      for (var i = 1; i < PlanLimits.maxSetsPerExercise; i++) {
        await tapText(tester, 'Dodaj seriju');
      }

      final button = tester.widget<OutlinedButton>(
        find.widgetWithText(OutlinedButton, 'Dodaj seriju'),
      );
      expect(button.onPressed, isNull);
      expect(find.text('Vježba može imati najviše 10 serija.'), findsOneWidget);
    });

    testWidgets('exercises stop at the limit with the reason shown', (
      tester,
    ) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');

      for (var i = 0; i < PlanLimits.maxExercisesPerWorkout; i++) {
        await addExercise(tester);
      }

      final button = tester.widget<OutlinedButton>(
        find.widgetWithText(OutlinedButton, 'Dodaj vježbu'),
      );
      expect(button.onPressed, isNull);
      expect(
        find.text('Trening može imati najviše 15 vježbi.'),
        findsOneWidget,
      );
    });

    testWidgets('a new set copies the previous one', (tester) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);
      await tester.enterText(setField(0), '6');
      await tester.enterText(setField(1), '8');
      await tester.pump();

      await tapText(tester, 'Dodaj seriju');
      await tapText(tester, 'Sačuvaj plan');

      final workout = (plans.sent.single['workouts'] as List).single as Map;
      final sets =
          ((workout['exercises'] as List).single as Map)['sets'] as List;
      expect(
        sets.map(
          (set) => '${(set as Map)['targetReps']}-${set['targetRepsMax']}',
        ),
        ['6-8', '6-8'],
      );
    });

    testWidgets(
      'tapping the number switches a set between normal and warm-up',
      (tester) async {
        final plans = FakePlanService();
        await pumpEditor(tester, plans: plans);
        await fillValidPlan(tester);
        await tapText(tester, 'Dodaj seriju');

        await tap(
          tester,
          find.byTooltip('Radna serija. Dodirnite za zagrijavanje.').first,
        );

        expect(find.text('W'), findsOneWidget);
        expect(
          find.text('1'),
          findsOneWidget,
          reason: 'working sets count without it',
        );
        await tapText(tester, 'Sačuvaj plan');
        final workout = (plans.sent.single['workouts'] as List).single as Map;
        final sets =
            ((workout['exercises'] as List).single as Map)['sets'] as List;
        expect(sets.map((set) => (set as Map)['setType']), [
          SetTypes.warmUp,
          SetTypes.normal,
        ]);
      },
    );

    testWidgets('swiping a set away offers undo and no confirmation', (
      tester,
    ) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');
      await addExercise(tester);
      await tapText(tester, 'Dodaj seriju');
      expect(find.byType(SetRow), findsNWidgets(2));

      await tester.drag(find.byType(SetRow).first, const Offset(-500, 0));
      await tester.pumpAndSettle();

      expect(find.byType(SetRow), findsOneWidget);
      expect(find.text('Serija 1 je uklonjena.'), findsOneWidget);
      expect(find.byType(AlertDialog), findsNothing);

      await tapText(tester, 'Poništi');

      expect(find.byType(SetRow), findsNWidgets(2));
    });

    testWidgets('the last set cannot be swiped away and the reason is shown', (
      tester,
    ) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');
      await addExercise(tester);

      await tester.drag(find.byType(SetRow), const Offset(-500, 0));
      await tester.pumpAndSettle();

      expect(find.byType(SetRow), findsOneWidget);
      expect(find.text(PlanReasons.lastSet), findsOneWidget);
    });

    testWidgets('the exercise menu moves it and sets every set unilateral', (
      tester,
    ) async {
      final plans = FakePlanService();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);
      await addExercise(tester, 'Mrtvo dizanje');
      await tap(tester, find.text('Dodaj seriju').last);

      await tap(tester, find.byTooltip('Izbornik vježbe').last);
      await tapMenuItem(tester, 'Pomjeri gore');
      await tap(tester, find.byTooltip('Izbornik vježbe').first);
      await tapMenuItem(tester, 'Unilateralno za sve serije');
      await tapText(tester, 'Sačuvaj plan');

      final workout = (plans.sent.single['workouts'] as List).single as Map;
      final exercises = workout['exercises'] as List;
      expect(exercises.map((item) => (item as Map)['exerciseId']), [6, 5]);
      final sets = (exercises.first as Map)['sets'] as List;
      expect(sets, hasLength(2));
      expect(sets.every((set) => (set as Map)['isUnilateral'] == true), isTrue);
      expect(
        ((exercises.last as Map)['sets'] as List).any(
          (set) => (set as Map)['isUnilateral'] == true,
        ),
        isFalse,
      );
    });

    testWidgets('replacing an exercise keeps its position and sets', (
      tester,
    ) async {
      final plans = FakePlanService()..existing = _planWithTargets();
      await pumpEditor(tester, plans: plans, planId: 2);
      await tapText(tester, 'Treninzi');

      await replaceFirstExercise(tester, 'Mrtvo dizanje');
      expect(find.text('Čučanj'), findsNothing);
      await tapText(tester, 'Sačuvaj plan');

      _expectReplacedExercise(plans.sent.single);
    });

    testWidgets('a client copy replaces an exercise the same way', (
      tester,
    ) async {
      final plans = FakeContentStore(_planWithTargets(isContentOnly: true));
      await pumpEditor(tester, plans: plans, planId: 2);

      await replaceFirstExercise(tester, 'Mrtvo dizanje');
      await tapText(tester, 'Sačuvaj plan');

      _expectReplacedExercise(plans.sent.single);
    });

    testWidgets('an own plan replaces an exercise the same way', (
      tester,
    ) async {
      final plans = FakeContentStore(_planWithTargets(isPersonal: true));
      await pumpEditor(tester, plans: plans, planId: 2);
      await tapText(tester, 'Treninzi');

      await replaceFirstExercise(tester, 'Mrtvo dizanje');
      await tapText(tester, 'Sačuvaj plan');

      _expectReplacedExercise(plans.sent.single);
    });

    testWidgets('the same exercise or leaving the picker changes nothing', (
      tester,
    ) async {
      final plans = FakePlanService()..existing = _planWithTargets();
      await pumpEditor(tester, plans: plans, planId: 2);
      await tapText(tester, 'Treninzi');

      await replaceFirstExercise(tester, 'Čučanj');
      await tap(tester, find.byTooltip('Izbornik vježbe').first);
      await tapMenuItem(tester, 'Zamijeni vježbu');
      await tap(tester, find.byIcon(Icons.arrow_back));
      await tap(tester, find.byIcon(Icons.arrow_back));

      // An unchanged plan closes without asking.
      expect(find.text('Odbaciti unesene podatke?'), findsNothing);
      expect(find.byType(PlanEditorPage), findsNothing);
      expect(plans.sent, isEmpty);
    });

    testWidgets('replacing an exercise drops its server message', (
      tester,
    ) async {
      final plans = _FailingPlans()..existing = _planWithOneSet();
      await pumpEditor(tester, plans: plans, planId: 2);
      await tapText(tester, 'Treninzi');
      await tapText(tester, 'Sačuvaj plan');
      expect(find.text('Odaberite vježbu.'), findsOneWidget);

      await replaceFirstExercise(tester, 'Mrtvo dizanje');

      expect(find.text('Odaberite vježbu.'), findsNothing);
    });

    testWidgets('removing an exercise asks first', (tester) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');
      await addExercise(tester);
      await addExercise(tester, 'Mrtvo dizanje');

      await tap(tester, find.byTooltip('Izbornik vježbe').first);
      await tapMenuItem(tester, 'Ukloni vježbu');
      expect(
        find.text('Ukloniti vježbu „Čučanj” sa svim serijama?'),
        findsOneWidget,
      );
      await tapText(tester, 'Ukloni');

      expect(find.byType(PlanExerciseCard), findsOneWidget);
    });

    testWidgets('workout move buttons change the order', (tester) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');
      await tapText(tester, 'Dodaj trening');
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Naziv treninga').last,
        'Dan B',
      );
      await tester.pump();
      await tap(tester, find.byTooltip('Pomjeri gore').last);

      final names = [
        for (final field in tester.widgetList<TextFormField>(
          find.widgetWithText(TextFormField, 'Naziv treninga'),
        ))
          tester
              .widget<EditableText>(
                find.descendant(
                  of: find.byWidget(field),
                  matching: find.byType(EditableText),
                ),
              )
              .controller
              .text,
      ];
      expect(names, ['Dan B', '']);
    });

    testWidgets('the only workout cannot be removed', (tester) async {
      await pumpEditor(tester, plans: FakePlanService());
      await tapText(tester, 'Treninzi');

      final remove = tester.widget<IconButton>(
        find.widgetWithIcon(IconButton, Icons.delete_outline).first,
      );
      expect(remove.onPressed, isNull);
      expect(remove.tooltip, 'Plan mora imati barem jedan trening.');
    });

    testWidgets('leaving a changed plan asks first', (tester) async {
      await pumpEditor(tester, plans: FakePlanService());
      await enter(tester, 'Naziv plana', 'Nešto');

      await tap(tester, find.byIcon(Icons.arrow_back));
      expect(find.text('Odbaciti unesene podatke?'), findsOneWidget);
      await tapText(tester, 'Otkaži');
      expect(find.text('Novi plan'), findsOneWidget);

      await tap(tester, find.byIcon(Icons.arrow_back));
      await tapText(tester, 'Odbaci');
      expect(find.text('Novi plan'), findsNothing);
    });

    testWidgets('Back and X are blocked while the plan is saving', (
      tester,
    ) async {
      final plans = FakePlanService()..saveGate = Completer<void>();
      await pumpEditor(tester, plans: plans);
      await fillValidPlan(tester);

      await tester.tap(find.text('Sačuvaj plan'));
      await tester.pump();

      expect(iconButton(tester, 'Nazad').onPressed, isNull);
      expect(iconButton(tester, 'Zatvori').onPressed, isNull);
      expect(iconButton(tester, 'Nazad').tooltip, 'Snimanje plana je u toku.');

      plans.saveGate!.complete();
      await tester.pumpAndSettle();
    });

    testWidgets('a published plan shows that buyers see changes at once', (
      tester,
    ) async {
      final plans = FakePlanService()
        ..existing = PlanDraft(
          id: 2,
          name: 'Plan za snagu',
          splitTypeId: 1,
          durationWeeks: 8,
          price: 19.5,
          isPublished: true,
          workouts: [PlanWorkoutDraft(id: 1, name: 'Dan A', exercises: [])],
        );
      await pumpEditor(tester, plans: plans, planId: 2);

      expect(
        find.text(
          'Plan je objavljen: izmjene su odmah vidljive njegovim kupcima.',
        ),
        findsOneWidget,
      );
      expect(find.text('19,50'), findsOneWidget);
    });

    testWidgets('a server message of a set shows on the workouts tab', (
      tester,
    ) async {
      final plans = _FailingPlans()..existing = _planWithOneSet();
      await pumpEditor(tester, plans: plans, planId: 2);

      await enter(tester, 'Naziv plana', 'Plan 2');
      await tapText(tester, 'Sačuvaj plan');

      expect(find.text('Odaberite vježbu.'), findsOneWidget);
      expect(find.text(PlanValidators.repsMaxMessage), findsOneWidget);
      expect(badgeCount('2'), findsOneWidget);
      expect(find.textContaining('Trening 1, vježba 1:'), findsOneWidget);
    });
  });
}

PlanDraft _planWithOneSet() => PlanDraft(
  id: 2,
  name: 'Plan',
  splitTypeId: 1,
  durationWeeks: 8,
  price: 19.5,
  workouts: [
    PlanWorkoutDraft(
      id: 1,
      name: 'Dan A',
      exercises: [
        PlanExerciseDraft(
          id: 1,
          exerciseId: 5,
          exerciseName: 'Čučanj',
          muscleGroupName: 'Noge',
          imageUrl: null,
          sets: [PlanSetDraft(id: 1, targetReps: 8)],
        ),
      ],
    ),
  ],
);

Future<void> replaceFirstExercise(WidgetTester tester, String name) async {
  await tap(tester, find.byTooltip('Izbornik vježbe').first);
  await tapMenuItem(tester, 'Zamijeni vježbu');
  // The name can also be on the card below the picker.
  await tester.tap(find.widgetWithText(ListTile, name));
  await tester.pumpAndSettle();
}

PlanDraft _planWithTargets({
  bool isPersonal = false,
  bool isContentOnly = false,
}) => PlanDraft(
  id: 2,
  name: 'Plan',
  splitTypeId: 1,
  durationWeeks: isPersonal ? null : 8,
  price: isPersonal ? null : 19.5,
  isPersonal: isPersonal,
  isContentOnly: isContentOnly,
  workouts: [
    PlanWorkoutDraft(
      id: 1,
      name: 'Dan A',
      exercises: [
        PlanExerciseDraft(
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
        ),
        PlanExerciseDraft(
          id: 12,
          exerciseId: 7,
          exerciseName: 'Potisak',
          muscleGroupName: 'Prsa',
          imageUrl: null,
          sets: [PlanSetDraft(id: 22, targetReps: 10)],
        ),
      ],
    ),
  ],
);

void _expectReplacedExercise(Map<String, dynamic> sent) {
  final workout = (sent['workouts'] as List).single as Map;
  final exercises = (workout['exercises'] as List).cast<Map>();
  expect(exercises.map((item) => item['id']), [11, 12]);
  expect(exercises.map((item) => item['exerciseId']), [6, 7]);
  expect((exercises.first['sets'] as List).single, {
    'id': 21,
    'setType': SetTypes.normal,
    'targetReps': 6,
    'targetRepsMax': 8,
    'targetRir': 2,
    'isUnilateral': true,
  });
}

/// A client's own plan or the copy a trainer edits.
class FakeContentStore implements PlanStore {
  FakeContentStore(this.existing);

  final PlanDraft existing;
  final sent = <Map<String, dynamic>>[];

  @override
  bool get isPersonal => existing.isPersonal;

  @override
  bool get isContentOnly => existing.isContentOnly;

  @override
  Future<PlanDraft> get(int id) async => existing;

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async {
    sent.add(plan.toJson());
    return plan;
  }
}

class _FailingPlans extends FakePlanService {
  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async =>
      throw const ApiException(
        'Podaci nisu ispravni.',
        statusCode: 400,
        fieldErrors: {
          'workouts[0].exercises[0].exerciseId': ['Odaberite vježbu.'],
          'workouts[0].exercises[0].sets[0].targetRepsMax': [
            'Gornja granica ponavljanja mora biti od 1 do 100.',
          ],
        },
      );
}
