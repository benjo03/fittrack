import 'dart:async';
import 'dart:typed_data';

import 'package:fittrack_mobile/payments/payment_sheet.dart';
import 'package:fittrack_mobile/screens/plan_details_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

final client = ApiClient(baseUrl: 'http://api.test');

const session = PurchaseSession(
  paymentId: 12,
  clientSecret: 'secret-value',
  publishableKey: 'pk_test_x',
  amount: 29.9,
  currency: 'bam',
);

PlanDetails plan({required bool isPaid}) => PlanDetails(
  name: 'Snaga 5x5',
  description: null,
  splitTypeName: 'Push Pull Legs',
  durationWeeks: 8,
  price: 29.9,
  trainerId: 701,
  trainerName: 'Amar Trener',
  averageRating: null,
  reviewCount: 0,
  isPaid: isPaid,
  workouts: const [
    PlanDetailsWorkout(
      name: 'Dan A',
      exercises: [
        PlanDetailsExercise(
          name: 'Potisak',
          muscleGroupName: 'Grudi',
          imageUrl: null,
          sets: null,
        ),
      ],
    ),
  ],
);

class FakeCatalog extends PlanCatalogService {
  FakeCatalog() : super(client);

  bool isPaid = false;
  ApiException? purchaseFailure;
  bool verifiedAsPaid = true;
  final calls = <String>[];

  @override
  Future<PlanDetails> details(int id) async => plan(isPaid: isPaid);

  @override
  Future<TrainerProfile> trainer(int id) async => const TrainerProfile(
    name: 'Amar Trener',
    bio: null,
    averageRating: null,
    reviewCount: 0,
    publishedPlanCount: 1,
  );

  @override
  Future<PurchaseSession> purchase(int planId) async {
    calls.add('purchase');
    final failure = purchaseFailure;
    if (failure != null) {
      throw failure;
    }
    return session;
  }

  @override
  Future<PaymentStatusResult> verifyPayment(int paymentId) async {
    calls.add('verify');
    isPaid = verifiedAsPaid;
    return PaymentStatusResult(
      isPaid: verifiedAsPaid,
      status: verifiedAsPaid ? 'Completed' : 'Pending',
    );
  }
}

class NoImages extends ExerciseService {
  NoImages() : super(client);

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

Future<void> pumpDetails(
  WidgetTester tester,
  FakeCatalog catalog,
  PaymentSheetPresenter presenter,
) async {
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
  final navigatorKey = GlobalKey<NavigatorState>();
  await tester.pumpWidget(
    MaterialApp(
      navigatorKey: navigatorKey,
      theme: AppTheme.dark(),
      home: const Scaffold(),
    ),
  );
  // Pushed, so the page has Back and X like in the app.
  unawaited(
    navigatorKey.currentState!.push(
      MaterialPageRoute<void>(
        builder: (_) => PlanDetailsPage(
          catalog: catalog,
          exercises: NoImages(),
          planId: 4,
          trainerId: 701,
          title: 'Snaga 5x5',
          presentPaymentSheet: presenter,
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> tapBuy(WidgetTester tester) async {
  await tester.tap(find.text('Kupi plan · 29,90 KM'));
  await tester.pumpAndSettle();
}

void main() {
  late FakeCatalog catalog;

  setUp(() => catalog = FakeCatalog());

  testWidgets('buying asks first and a cancelled dialog buys nothing', (
    tester,
  ) async {
    await pumpDetails(
      tester,
      catalog,
      (_) async => PaymentSheetOutcome.completed,
    );

    await tapBuy(tester);
    expect(find.text('Kupovina plana'), findsOneWidget);
    expect(
      find.textContaining('29,90 KM. Plaćanje se obavlja'),
      findsOneWidget,
    );

    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();

    expect(catalog.calls, isEmpty);
    expect(find.text('Kupi plan · 29,90 KM'), findsOneWidget);
  });

  testWidgets('a paid purchase shows Plaćeno and hides the buy button', (
    tester,
  ) async {
    PurchaseSession? shown;
    await pumpDetails(tester, catalog, (value) async {
      shown = value;
      return PaymentSheetOutcome.completed;
    });

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pumpAndSettle();

    expect(shown?.paymentId, 12);
    expect(catalog.calls, ['purchase', 'verify']);
    expect(find.text('Plaćeno'), findsOneWidget);
    expect(find.textContaining('Kupi plan'), findsNothing);
    expect(
      find.text('Plaćanje je uspješno. Trener će pregledati vaš zahtjev.'),
      findsOneWidget,
    );
    expect(find.textContaining('potvrdi vaš zahtjev'), findsOneWidget);
  });

  testWidgets('a plan that is already paid has no buy button', (tester) async {
    catalog.isPaid = true;
    await pumpDetails(
      tester,
      catalog,
      (_) async => PaymentSheetOutcome.completed,
    );

    expect(find.text('Plaćeno'), findsOneWidget);
    expect(find.textContaining('Kupi plan'), findsNothing);
  });

  testWidgets('a closed payment sheet does not ask the server to verify', (
    tester,
  ) async {
    await pumpDetails(
      tester,
      catalog,
      (_) async => PaymentSheetOutcome.cancelled,
    );

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pumpAndSettle();

    expect(catalog.calls, ['purchase']);
    expect(
      find.text('Plaćanje je otkazano. Plan nije kupljen.'),
      findsOneWidget,
    );
    expect(find.text('Kupi plan · 29,90 KM'), findsOneWidget);
  });

  testWidgets('a refused card shows its message and the plan stays unpaid', (
    tester,
  ) async {
    await pumpDetails(tester, catalog, (_) async {
      throw const PaymentSheetFailure('Kartica je odbijena.');
    });

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pumpAndSettle();

    expect(find.text('Kartica je odbijena.'), findsOneWidget);
    expect(find.text('Plaćeno'), findsNothing);
    expect(find.text('Kupi plan · 29,90 KM'), findsOneWidget);
  });

  testWidgets('the server message of a refused purchase is shown', (
    tester,
  ) async {
    catalog.purchaseFailure = const ApiException(
      'Već ste kupili ovaj plan.',
      statusCode: 409,
    );
    await pumpDetails(
      tester,
      catalog,
      (_) async => PaymentSheetOutcome.completed,
    );

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pumpAndSettle();

    expect(find.text('Već ste kupili ovaj plan.'), findsOneWidget);
    expect(catalog.calls, ['purchase']);
  });

  testWidgets('a payment the server has not confirmed yet can be retried', (
    tester,
  ) async {
    catalog.verifiedAsPaid = false;
    await pumpDetails(
      tester,
      catalog,
      (_) async => PaymentSheetOutcome.completed,
    );

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pumpAndSettle();

    expect(find.textContaining('još nije potvrđeno'), findsOneWidget);
    expect(find.text('Plaćeno'), findsNothing);
    expect(find.text('Kupi plan · 29,90 KM'), findsOneWidget);
  });

  testWidgets('while a purchase runs the button, Back and X are disabled', (
    tester,
  ) async {
    final sheet = Completer<PaymentSheetOutcome>();
    await pumpDetails(tester, catalog, (_) => sheet.future);

    await tapBuy(tester);
    await tester.tap(find.text('Kupi'));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));

    expect(
      find.text('Plaćanje je u toku. Sačekajte završetak.'),
      findsOneWidget,
    );
    expect(find.byTooltip('Plaćanje je u toku.'), findsNWidgets(2));
    final button = tester.widget<FilledButton>(find.byType(FilledButton));
    expect(button.onPressed, isNull);

    sheet.complete(PaymentSheetOutcome.completed);
    await tester.pumpAndSettle();
    expect(find.text('Plaćeno'), findsOneWidget);
  });
}
