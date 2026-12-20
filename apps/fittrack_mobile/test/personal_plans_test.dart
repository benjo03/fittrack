import 'dart:typed_data';

import 'package:fittrack_mobile/screens/my_plans_screen.dart';
import 'package:fittrack_mobile/screens/personal_plans_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

final client = ApiClient(baseUrl: 'http://api.test');

PersonalPlanListItem item(int id, String name) => PersonalPlanListItem(
  id: id,
  name: name,
  splitTypeName: 'Push Pull Legs',
  workoutCount: 2,
  createdAt: DateTime.utc(2026, 12, 3, 10),
);

class FakePersonalPlanService extends PersonalPlanService {
  FakePersonalPlanService() : super(client);

  final items = [item(2, 'Noge kod kuće'), item(1, 'Ruke i ramena')];
  int extraCount = 0;
  final searches = <String>[];
  final sent = <Map<String, dynamic>>[];
  final deleted = <int>[];
  ApiException? deleteFailure;

  @override
  Future<PagedResult<PersonalPlanListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    searches.add(search);
    final found = items.where((value) => value.name.contains(search)).toList();
    return PagedResult(
      items: found,
      page: page,
      pageSize: pageSize,
      totalCount: found.length + (search.isEmpty ? extraCount : 0),
      totalPages: 1,
    );
  }

  @override
  Future<PlanDraft> create(PlanDraft plan) async {
    sent.add(plan.toJson());
    items.insert(0, item(9, plan.name.trim()));
    return PlanDraft(id: 9, name: plan.name.trim(), isPersonal: true);
  }

  @override
  Future<void> delete(int id) async {
    final failure = deleteFailure;
    if (failure != null) {
      throw failure;
    }
    deleted.add(id);
    items.removeWhere((value) => value.id == id);
  }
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
  }) async => PagedResult(
    items: [exercise(5, 'Čučanj')],
    page: page,
    pageSize: pageSize,
    totalCount: 1,
    totalPages: 1,
  );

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

Widget screenOf(
  FakePersonalPlanService plans, {
  List<ReferenceOption> options = splitTypes,
}) => MaterialApp(
  theme: AppTheme.dark(),
  home: Scaffold(
    body: PersonalPlansScreen(
      plans: plans,
      exercises: FakeExerciseService(),
      splitTypes: FakeReferenceData(options),
      muscleGroups: FakeReferenceData(const [
        ReferenceOption(id: 1, name: 'Noge'),
      ]),
    ),
  ),
);

Future<void> pumpScreen(
  WidgetTester tester,
  FakePersonalPlanService plans, {
  List<ReferenceOption> options = splitTypes,
}) async {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(screenOf(plans, options: options));
  await tester.pumpAndSettle();
}

Future<void> tap(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder.first);
  await tester.pumpAndSettle();
  await tester.tap(finder.first);
  await tester.pumpAndSettle();
}

Future<void> enter(WidgetTester tester, String label, String value) async {
  await tester.enterText(find.widgetWithText(TextFormField, label), value);
  await tester.pump();
}

OutlinedButton newPlanButton(WidgetTester tester) =>
    tester.widget(find.widgetWithText(OutlinedButton, 'Novi plan'));

void main() {
  testWidgets('lists own plans and searches by name', (tester) async {
    final plans = FakePersonalPlanService();
    await pumpScreen(tester, plans);

    expect(find.text('Noge kod kuće'), findsOneWidget);
    expect(find.text('Ruke i ramena'), findsOneWidget);
    expect(find.text('Push Pull Legs · 2 treninga'), findsNWidgets(2));
    expect(find.text('Kreiran: 03.12.2026.'), findsNWidgets(2));

    await tester.enterText(find.byType(TextField).first, 'Ruke');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();

    expect(plans.searches.last, 'Ruke');
    expect(find.text('Noge kod kuće'), findsNothing);
  });

  testWidgets('an empty list and an empty search say so', (tester) async {
    final plans = FakePersonalPlanService()..items.clear();
    await pumpScreen(tester, plans);
    expect(find.text('Još nemate nijedan vlastiti plan.'), findsOneWidget);

    await tester.enterText(find.byType(TextField).first, 'xyz');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    expect(
      find.text('Nijedan vlastiti plan ne odgovara pretrazi.'),
      findsOneWidget,
    );
  });

  testWidgets('a new plan has no weeks, price or publishing and saves', (
    tester,
  ) async {
    final plans = FakePersonalPlanService();
    await pumpScreen(tester, plans);

    await tap(tester, find.widgetWithText(OutlinedButton, 'Novi plan'));

    expect(find.text('Novi vlastiti plan'), findsOneWidget);
    expect(find.text('Trajanje (sedmice)'), findsNothing);
    expect(find.text('Cijena'), findsNothing);
    expect(find.byTooltip('Nazad'), findsOneWidget);
    expect(find.byTooltip('Zatvori'), findsOneWidget);

    await enter(tester, 'Naziv plana', '  Leđa kod kuće ');
    await tap(tester, find.byType(DropdownButtonFormField<int>));
    await tap(tester, find.text('Full body'));
    await tap(tester, find.text('Treninzi'));
    await enter(tester, 'Naziv treninga', 'Dan A');
    await tap(tester, find.text('Dodaj vježbu'));
    await tap(tester, find.text('Čučanj'));
    await tap(tester, find.text('Sačuvaj plan'));

    final body = plans.sent.single;
    expect(body['name'], 'Leđa kod kuće');
    expect(body['splitTypeId'], 2);
    expect(body.containsKey('durationWeeks'), isFalse);
    expect(body.containsKey('price'), isFalse);
    expect(
      find.text('Vlastiti plan „Leđa kod kuće” je kreiran.'),
      findsOneWidget,
    );
    expect(find.text('Leđa kod kuće'), findsOneWidget);
  });

  testWidgets('saving without a name shows the message under the field', (
    tester,
  ) async {
    final plans = FakePersonalPlanService();
    await pumpScreen(tester, plans);

    await tap(tester, find.widgetWithText(OutlinedButton, 'Novi plan'));
    await tap(tester, find.text('Sačuvaj plan'));

    expect(find.text(PlanValidators.name('')!), findsOneWidget);
    expect(plans.sent, isEmpty);
  });

  testWidgets('at 20 plans the new plan button is disabled with the reason', (
    tester,
  ) async {
    final plans = FakePersonalPlanService()
      ..extraCount = PlanLimits.maxPersonalPlans - 2;
    await pumpScreen(tester, plans);

    expect(newPlanButton(tester).onPressed, isNull);
    expect(
      find.text(
        'Imate ${PlanLimits.maxPersonalPlans} vlastitih planova, što je '
        'najviše. Obrišite jedan da biste dodali novi.',
      ),
      findsOneWidget,
    );
  });

  testWidgets('without a split type the form does not open and says why', (
    tester,
  ) async {
    await pumpScreen(tester, FakePersonalPlanService(), options: const []);

    expect(newPlanButton(tester).onPressed, isNull);
    expect(
      find.text('Administrator još nije dodao nijednu vrstu splita.'),
      findsOneWidget,
    );
  });

  testWidgets('delete asks first and then removes the plan', (tester) async {
    final plans = FakePersonalPlanService();
    await pumpScreen(tester, plans);

    await tap(tester, find.byTooltip('Obriši plan'));
    expect(find.text('Brisanje vlastitog plana'), findsOneWidget);
    await tap(tester, find.widgetWithText(TextButton, 'Otkaži'));
    expect(plans.deleted, isEmpty);

    await tap(tester, find.byTooltip('Obriši plan'));
    await tap(tester, find.widgetWithText(FilledButton, 'Obriši'));

    expect(plans.deleted, [2]);
    expect(
      find.text('Vlastiti plan „Noge kod kuće” je obrisan.'),
      findsOneWidget,
    );
    expect(find.text('Noge kod kuće'), findsNothing);
  });

  testWidgets('a refused delete shows the server message and keeps the plan', (
    tester,
  ) async {
    final plans = FakePersonalPlanService()
      ..deleteFailure = const ApiException(
        'Plan se ne može obrisati jer trening „Dan A“ iz njega je u toku.',
      );
    await pumpScreen(tester, plans);

    await tap(tester, find.byTooltip('Obriši plan'));
    await tap(tester, find.widgetWithText(FilledButton, 'Obriši'));

    expect(
      find.text(
        'Plan se ne može obrisati jer trening „Dan A“ iz njega je u toku.',
      ),
      findsOneWidget,
    );
    expect(find.text('Noge kod kuće'), findsOneWidget);
  });

  testWidgets('"Moji planovi" has the tabs Kupljeni and Vlastiti', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.dark(),
        home: Scaffold(
          body: MyPlansScreen(
            clientPlans: ClientPlanService(client),
            personalPlans: FakePersonalPlanService(),
            exercises: FakeExerciseService(),
            splitTypes: FakeReferenceData(splitTypes),
            muscleGroups: FakeReferenceData(const []),
          ),
        ),
      ),
    );
    await tester.pump();

    expect(find.text('Kupljeni'), findsOneWidget);
    expect(find.text('Vlastiti'), findsOneWidget);

    await tester.tap(find.text('Vlastiti'));
    await tester.pumpAndSettle();

    expect(find.text('Noge kod kuće'), findsOneWidget);
  });
}
