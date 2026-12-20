import 'dart:typed_data';

import 'package:fittrack_mobile/screens/plan_catalog_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

final client = ApiClient(baseUrl: 'http://api.test');

CatalogPlan card(
  int id,
  String name, {
  double price = 29.9,
  double? rating,
  int reviews = 0,
}) => CatalogPlan(
  id: id,
  name: name,
  description: null,
  splitTypeName: 'Push Pull Legs',
  durationWeeks: 8,
  price: price,
  trainerId: 700 + id,
  trainerName: 'Amar Trener',
  workoutCount: 3,
  averageRating: rating,
  reviewCount: reviews,
);

PlanDetails samplePlan({bool withSets = false}) => PlanDetails(
  name: 'Snaga 5x5',
  description: 'Plan za snagu.',
  splitTypeName: 'Push Pull Legs',
  durationWeeks: 8,
  price: 29.9,
  trainerId: 701,
  trainerName: 'Amar Trener',
  averageRating: null,
  reviewCount: 0,
  workouts: [
    PlanDetailsWorkout(
      name: 'Dan A',
      exercises: [
        PlanDetailsExercise(
          name: 'Potisak',
          muscleGroupName: 'Grudi',
          imageUrl: '/exercises/9/image?v=a',
          sets: withSets
              ? const [
                  PlanDetailsSet(
                    isWarmUp: true,
                    targetReps: 12,
                    targetRepsMax: null,
                    targetRir: null,
                  ),
                  PlanDetailsSet(
                    isWarmUp: false,
                    targetReps: 8,
                    targetRepsMax: 12,
                    targetRir: 2,
                  ),
                ]
              : null,
        ),
      ],
    ),
    const PlanDetailsWorkout(name: 'Dan B', exercises: []),
  ],
);

class FakeCatalog extends PlanCatalogService {
  FakeCatalog() : super(client);

  List<CatalogPlan> cards = [
    card(1, 'Snaga 5x5', rating: 4.5, reviews: 2),
    card(2, 'Masa za početnike'),
  ];
  final filters = <CatalogFilter>[];
  ApiException? listFailure;
  bool full = false;
  TrainerProfile? profile = const TrainerProfile(
    name: 'Amar Trener',
    bio: null,
    averageRating: null,
    reviewCount: 0,
    publishedPlanCount: 2,
  );

  @override
  Future<PagedResult<CatalogPlan>> list({
    required int page,
    required int pageSize,
    CatalogFilter filter = const CatalogFilter(),
  }) async {
    filters.add(filter);
    final failure = listFailure;
    if (failure != null) {
      listFailure = null;
      throw failure;
    }
    final found = filter.hasSheetFilters ? <CatalogPlan>[] : cards;
    return PagedResult(
      items: found,
      page: page,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<PlanDetails> details(int id) async => samplePlan(withSets: full);

  @override
  Future<TrainerProfile> trainer(int id) async {
    final result = profile;
    if (result == null) {
      throw ApiException('Trener nije pronađen.');
    }
    return result;
  }
}

class CountingExercises extends ExerciseService {
  CountingExercises() : super(client);

  final loaded = <String>[];

  @override
  Future<Uint8List> imageBytes(String imageUrl) async {
    loaded.add(imageUrl);
    return Uint8List(0);
  }
}

class FakeSplitTypes extends ReferenceDataService {
  FakeSplitTypes() : super(client, '/x');

  @override
  Future<List<ReferenceOption>> listAll() async => const [
    ReferenceOption(id: 1, name: 'Push Pull Legs'),
    ReferenceOption(id: 2, name: 'Full body'),
  ];
}

Future<void> pumpCatalog(
  WidgetTester tester,
  FakeCatalog catalog,
  CountingExercises exercises,
) async {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: PlanCatalogScreen(
          catalog: catalog,
          exercises: exercises,
          splitTypes: FakeSplitTypes(),
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> openFilters(WidgetTester tester) async {
  await tester.tap(find.byIcon(Icons.filter_list));
  await tester.pumpAndSettle();
}

Future<void> enter(WidgetTester tester, String label, String value) async {
  await tester.enterText(
    find.descendant(
      of: find.byType(Form),
      matching: find.widgetWithText(TextFormField, label).first,
    ),
    value,
  );
  await tester.pump();
}

void main() {
  late FakeCatalog catalog;
  late CountingExercises exercises;

  setUp(() {
    catalog = FakeCatalog();
    exercises = CountingExercises();
  });

  group('catalog', () {
    testWidgets('shows the cards with price, trainer and rating', (
      tester,
    ) async {
      await pumpCatalog(tester, catalog, exercises);

      expect(find.text('Snaga 5x5'), findsOneWidget);
      expect(find.text('29,90 KM'), findsNWidgets(2));
      expect(find.text('4,5 (2 ocjene)'), findsOneWidget);
      expect(find.text('Još nema ocjena'), findsOneWidget);
      expect(find.textContaining('Trener: Amar Trener'), findsNWidgets(2));
      // Database ids never reach the screen.
      expect(find.textContaining('701'), findsNothing);
      expect(find.textContaining('702'), findsNothing);
    });

    testWidgets('a new sort is sent to the server', (tester) async {
      await pumpCatalog(tester, catalog, exercises);

      await tester.tap(find.byType(DropdownButtonFormField<PlanSort>));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Najbolje ocijenjeni').last);
      await tester.pumpAndSettle();

      expect(catalog.filters.last.sort, PlanSort.rating);
    });

    testWidgets('search is sent after a pause', (tester) async {
      await pumpCatalog(tester, catalog, exercises);

      await tester.enterText(find.byType(TextField).first, 'masa');
      await tester.pump(const Duration(milliseconds: 400));
      await tester.pumpAndSettle();

      expect(catalog.filters.last.search, 'masa');
    });

    testWidgets('filters are sent and shown as a chip', (tester) async {
      await pumpCatalog(tester, catalog, exercises);

      await openFilters(tester);
      await enter(tester, 'Od', '4');
      await tester.tap(find.text('Primijeni'));
      await tester.pumpAndSettle();

      expect(catalog.filters.last.minWeeks, 4);
      expect(find.text('od 4 sedmica'), findsOneWidget);
      expect(
        find.text('Nijedan plan ne odgovara odabranim filterima ili pretrazi.'),
        findsOneWidget,
      );

      await tester.tap(find.text('Poništi filtere'));
      await tester.pumpAndSettle();

      expect(catalog.filters.last.hasSheetFilters, isFalse);
      expect(find.text('Snaga 5x5'), findsOneWidget);
    });

    testWidgets('a from value above the to value is refused under the field', (
      tester,
    ) async {
      await pumpCatalog(tester, catalog, exercises);
      final sentBefore = catalog.filters.length;

      await openFilters(tester);
      await enter(tester, 'Od', '12');
      await tester.enterText(
        find
            .descendant(
              of: find.byType(Form),
              matching: find.widgetWithText(TextFormField, 'Do'),
            )
            .first,
        '4',
      );
      await tester.tap(find.text('Primijeni'));
      await tester.pumpAndSettle();

      expect(find.text(PlanValidators.weeksRangeMessage), findsOneWidget);
      expect(catalog.filters.length, sentBefore);
    });

    testWidgets('clearing is disabled with a reason while nothing is set', (
      tester,
    ) async {
      await pumpCatalog(tester, catalog, exercises);

      await openFilters(tester);

      expect(find.text('Nijedan filter nije postavljen.'), findsOneWidget);
      final button = tester.widget<OutlinedButton>(
        find.widgetWithText(OutlinedButton, 'Poništi filtere'),
      );
      expect(button.onPressed, isNull);
    });

    testWidgets('an empty catalog says why', (tester) async {
      catalog.cards = [];
      await pumpCatalog(tester, catalog, exercises);

      expect(find.text('Trenutno nema objavljenih planova.'), findsOneWidget);
    });

    testWidgets('a server error is shown and can be retried', (tester) async {
      catalog.listFailure = ApiException('Server nije dostupan.');
      await pumpCatalog(tester, catalog, exercises);

      expect(find.text('Server nije dostupan.'), findsOneWidget);

      await tester.tap(find.text('Pokušaj ponovo'));
      await tester.pumpAndSettle();

      expect(find.text('Snaga 5x5'), findsOneWidget);
    });
  });

  group('details', () {
    Future<void> openDetails(WidgetTester tester) async {
      await pumpCatalog(tester, catalog, exercises);
      await tester.tap(find.text('Snaga 5x5'));
      await tester.pumpAndSettle();
    }

    testWidgets('shows the plan, the trainer and the workouts', (tester) async {
      await openDetails(tester);

      expect(find.text('Plan za snagu.'), findsOneWidget);
      expect(find.text('29,90 KM'), findsOneWidget);
      expect(find.text('Trener: Amar Trener'), findsOneWidget);
      expect(find.text('Dan A'), findsOneWidget);
      expect(find.text('Dan B'), findsOneWidget);
      expect(find.byTooltip('Nazad'), findsOneWidget);
      expect(find.byTooltip('Zatvori'), findsOneWidget);
    });

    testWidgets('exercise images load only when a workout is expanded', (
      tester,
    ) async {
      await openDetails(tester);
      expect(exercises.loaded, isEmpty);
      expect(find.text('Potisak'), findsNothing);

      await tester.tap(find.text('Dan A'));
      await tester.pumpAndSettle();

      expect(find.text('Potisak'), findsOneWidget);
      expect(find.text('Grudi'), findsOneWidget);
      expect(exercises.loaded, ['/exercises/9/image?v=a']);
    });

    testWidgets('a preview has no reps and says when they are visible', (
      tester,
    ) async {
      await openDetails(tester);
      await tester.tap(find.text('Dan A'));
      await tester.pumpAndSettle();

      expect(
        find.text('Serije i ponavljanja vidljivi su nakon kupovine plana.'),
        findsOneWidget,
      );
      expect(find.textContaining('8-12'), findsNothing);
    });

    testWidgets('a full plan shows a rep range as 8-12', (tester) async {
      catalog.full = true;
      await openDetails(tester);
      await tester.tap(find.text('Dan A'));
      await tester.pumpAndSettle();

      expect(find.textContaining('8-12'), findsOneWidget);
      expect(find.textContaining('12 (zagrijavanje)'), findsOneWidget);
      expect(
        find.text('Serije i ponavljanja vidljivi su nakon kupovine plana.'),
        findsNothing,
      );
    });

    testWidgets('the trainer card opens the profile without a rating', (
      tester,
    ) async {
      await openDetails(tester);

      await tester.tap(find.text('Trener: Amar Trener'));
      await tester.pumpAndSettle();

      expect(find.text('Amar Trener'), findsOneWidget);
      expect(find.text('Još nema ocjena'), findsWidgets);
      expect(find.text('Trener još nije dodao opis.'), findsOneWidget);
      expect(find.text('Objavljeni planovi (2)'), findsOneWidget);
      expect(find.text('Masa za početnike'), findsOneWidget);
    });

    testWidgets('a trainer that cannot be read does not block the plan', (
      tester,
    ) async {
      catalog.profile = null;
      await openDetails(tester);

      expect(find.text('Dan A'), findsOneWidget);
      expect(find.byIcon(Icons.chevron_right), findsNothing);
    });
  });
}
