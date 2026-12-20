import 'dart:convert';
import 'dart:typed_data';

import 'package:fittrack_mobile/payments/payment_sheet.dart';
import 'package:fittrack_mobile/screens/plan_catalog_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
// The test answers the verify call through the real service, so it needs the
// http client types that the shared package already depends on.
// ignore: depend_on_referenced_packages
import 'package:http/http.dart' as http;
// ignore: depend_on_referenced_packages
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

const session = PurchaseSession(
  paymentId: 12,
  clientSecret: 'secret-value',
  publishableKey: 'pk_test_x',
  amount: 29.9,
  currency: 'bam',
);

/// Answers like the server: the paid flag is false until a verify call finds
/// the payment completed, and then it stays true for every later read.
class ServerLikeCatalog extends PlanCatalogService {
  ServerLikeCatalog._(this.server) : super(_apiFor(server));

  factory ServerLikeCatalog({bool paid = false}) =>
      ServerLikeCatalog._(ServerState(paid: paid));

  final ServerState server;
  int listCalls = 0;
  int detailsCalls = 0;

  static ApiClient _apiFor(ServerState server) => ApiClient(
    baseUrl: 'http://api.test',
    httpClient: MockClient((request) async {
      if (request.url.path == '/payments/12/verify') {
        server.paid = true;
        return http.Response.bytes(
          utf8.encode(
            jsonEncode({
              'paymentId': 12,
              'clientPlanId': 11,
              'status': 'Completed',
              'isPaid': true,
            }),
          ),
          200,
        );
      }
      return http.Response('{}', 404);
    }),
  );

  @override
  Future<PagedResult<CatalogPlan>> list({
    required int page,
    required int pageSize,
    CatalogFilter filter = const CatalogFilter(),
  }) async {
    listCalls++;
    return PagedResult(
      items: [
        CatalogPlan(
          id: 4,
          name: 'Snaga 5x5',
          description: null,
          splitTypeName: 'Push Pull Legs',
          durationWeeks: 8,
          price: 29.9,
          trainerId: 701,
          trainerName: 'Amar Trener',
          workoutCount: 1,
          averageRating: null,
          reviewCount: 0,
          isPaid: server.paid,
        ),
      ],
      page: page,
      pageSize: pageSize,
      totalCount: 1,
      totalPages: 1,
    );
  }

  @override
  Future<PlanDetails> details(int id) async {
    detailsCalls++;
    return PlanDetails(
      name: 'Snaga 5x5',
      description: null,
      splitTypeName: 'Push Pull Legs',
      durationWeeks: 8,
      price: 29.9,
      trainerId: 701,
      trainerName: 'Amar Trener',
      averageRating: null,
      reviewCount: 0,
      isPaid: server.paid,
      workouts: const [PlanDetailsWorkout(name: 'Dan A', exercises: [])],
    );
  }

  @override
  Future<TrainerProfile> trainer(int id) async => const TrainerProfile(
    name: 'Amar Trener',
    bio: null,
    averageRating: null,
    reviewCount: 0,
    publishedPlanCount: 1,
  );

  @override
  Future<PurchaseSession> purchase(int planId) async => session;
}

class ServerState {
  ServerState({required this.paid});

  bool paid;
}

class NoImages extends ExerciseService {
  NoImages() : super(ApiClient(baseUrl: 'http://api.test'));

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

class NoSplitTypes extends ReferenceDataService {
  NoSplitTypes() : super(ApiClient(baseUrl: 'http://api.test'), '/x');

  @override
  Future<List<ReferenceOption>> listAll() async => const [];
}

Future<void> pumpCatalog(WidgetTester tester, ServerLikeCatalog catalog) async {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: PlanCatalogScreen(
          catalog: catalog,
          exercises: NoImages(),
          splitTypes: NoSplitTypes(),
          presentPaymentSheet: (_) async => PaymentSheetOutcome.completed,
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('a paid plan shows Plaćeno on its card and on its details', (
    tester,
  ) async {
    await pumpCatalog(tester, ServerLikeCatalog(paid: true));

    expect(find.text('Plaćeno'), findsOneWidget);

    await tester.tap(find.text('Snaga 5x5'));
    await tester.pumpAndSettle();

    // The details page is on top; the card under it is off stage.
    expect(find.text('Plaćeno'), findsOneWidget);
    expect(find.text('Plaćeno', skipOffstage: false), findsNWidgets(2));
    expect(find.textContaining('Kupi plan'), findsNothing);
  });

  testWidgets(
    'after a successful payment the details and the catalog card change and '
    'stay changed when the plan is opened again',
    (tester) async {
      final catalog = ServerLikeCatalog();
      await pumpCatalog(tester, catalog);
      expect(find.text('Plaćeno'), findsNothing);

      await tester.tap(find.text('Snaga 5x5'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Kupi plan · 29,90 KM'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Kupi'));
      await tester.pumpAndSettle();

      expect(find.textContaining('Kupi plan'), findsNothing);
      expect(find.text('Plaćeno'), findsOneWidget);
      // The card under the details page was read again after the payment.
      expect(find.text('Plaćeno', skipOffstage: false), findsNWidgets(2));
      expect(catalog.listCalls, 2);

      await tester.tap(find.byTooltip('Nazad'));
      await tester.pumpAndSettle();
      expect(find.text('Plaćeno'), findsOneWidget);

      await tester.tap(find.text('Snaga 5x5'));
      await tester.pumpAndSettle();
      expect(find.text('Plaćeno'), findsOneWidget);
      expect(find.textContaining('Kupi plan'), findsNothing);
    },
  );

  testWidgets('a fresh app start reads the paid state from the server', (
    tester,
  ) async {
    final server = ServerLikeCatalog();
    await pumpCatalog(tester, server);
    expect(find.text('Plaćeno'), findsNothing);

    // The payment completes; a new service stands for a restarted app.
    server.server.paid = true;
    await tester.pumpWidget(const SizedBox.shrink());
    await pumpCatalog(tester, ServerLikeCatalog(paid: true));

    expect(find.text('Plaćeno'), findsOneWidget);
  });
}
