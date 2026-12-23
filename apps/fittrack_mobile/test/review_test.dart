import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'client_plan_flow_test.dart';

/// Keeps the rating it was sent, like the API does.
class FakeReviewService extends FakeClientPlanService {
  FakeReviewService(super.current, {this.stored});

  ClientPlanReview? stored;

  @override
  Future<ClientPlanDetails> details(int id) async =>
      ClientPlanDetails(item: current, history: history, review: stored);

  @override
  Future<ClientPlanDetails> review(int id, int rating, String? comment) async {
    final error = failure;
    if (error != null) {
      throw error;
    }
    calls.add('review: $rating $comment');
    stored = ClientPlanReview(
      rating: rating,
      comment: comment,
      createdAt: DateTime.utc(2026, 12, 20),
    );
    return details(id);
  }
}

FakeReviewService completed({ClientPlanReview? stored}) => FakeReviewService(
  item(status: ClientPlanStatuses.completed),
  stored: stored,
);

final rateButton = find.widgetWithText(OutlinedButton, 'Ocijeni trenera');
final closeButton = find.descendant(
  of: find.byType(AlertDialog),
  matching: find.byTooltip('Zatvori'),
);
final sendButton = find.widgetWithText(FilledButton, 'Pošalji ocjenu');

Future<void> openDialog(WidgetTester tester, FakeReviewService service) async {
  await pumpDetails(tester, service, isTrainer: false);
  await tester.tap(rateButton);
  await tester.pumpAndSettle();
}

Future<void> tapAndSettle(WidgetTester tester, Finder finder) async {
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

void main() {
  const reasons = {
    ClientPlanStatuses.pending:
        'Trenera možete ocijeniti nakon što plan bude završen.',
    ClientPlanStatuses.confirmed:
        'Trenera možete ocijeniti nakon što plan bude završen.',
    ClientPlanStatuses.cancelled: 'Otkazan plan nije moguće ocijeniti.',
  };
  for (final entry in reasons.entries) {
    testWidgets('rating a ${entry.key} plan is disabled with the reason', (
      tester,
    ) async {
      final service = FakeReviewService(item(status: entry.key));

      await pumpDetails(tester, service, isTrainer: false);

      expect(tester.widget<OutlinedButton>(rateButton).onPressed, isNull);
      expect(find.byTooltip(entry.value), findsOneWidget);
    });
  }

  testWidgets('a rated plan shows the rating and cannot be rated again', (
    tester,
  ) async {
    final service = completed(
      stored: ClientPlanReview(
        rating: 4,
        comment: 'Dobar plan.',
        createdAt: DateTime.utc(2026, 12, 20),
      ),
    );

    await pumpDetails(tester, service, isTrainer: false);

    expect(find.text('Ocjena trenera'), findsOneWidget);
    expect(find.text('Dobar plan.'), findsOneWidget);
    expect(find.byIcon(Icons.star), findsNWidgets(4));
    expect(tester.widget<OutlinedButton>(rateButton).onPressed, isNull);
    expect(find.byTooltip('Ovaj plan ste već ocijenili.'), findsOneWidget);
  });

  testWidgets('a trainer sees the rating but cannot rate', (tester) async {
    final service = completed(
      stored: ClientPlanReview(rating: 5, createdAt: DateTime.utc(2026)),
    );

    await pumpDetails(tester, service, isTrainer: true);

    expect(find.text('Ocjena trenera'), findsOneWidget);
    expect(rateButton, findsNothing);
  });

  testWidgets('stars are required before anything is sent', (tester) async {
    final service = completed();
    await openDialog(tester, service);

    await tapAndSettle(tester, sendButton);

    expect(find.text('Ocjena je obavezna.'), findsOneWidget);
    expect(service.calls, isEmpty);
  });

  testWidgets('sending asks first and then shows the saved rating', (
    tester,
  ) async {
    final service = completed();
    await openDialog(tester, service);
    await tapAndSettle(tester, find.byTooltip('Ocjena 4 od 5'));
    await tester.enterText(find.byType(TextFormField), ' Dobar plan. ');

    await tapAndSettle(tester, sendButton);
    expect(
      find.text('Ocjenu kasnije nije moguće izmijeniti. Poslati?'),
      findsOneWidget,
    );
    expect(service.calls, isEmpty);
    await tapAndSettle(tester, find.widgetWithText(FilledButton, 'Pošalji'));

    expect(service.calls, ['review: 4 Dobar plan.']);
    expect(find.text('Vaša ocjena trenera je sačuvana.'), findsOneWidget);
    expect(find.text('Dobar plan.'), findsOneWidget);
  });

  testWidgets('closing a filled dialog asks before discarding', (tester) async {
    final service = completed();
    await openDialog(tester, service);
    await tapAndSettle(tester, find.byTooltip('Ocjena 2 od 5'));

    await tapAndSettle(tester, closeButton);
    expect(find.text('Odbaciti ocjenu?'), findsOneWidget);
    await tapAndSettle(tester, find.widgetWithText(TextButton, 'Otkaži'));
    expect(sendButton, findsOneWidget);
    await tapAndSettle(tester, find.widgetWithText(TextButton, 'Odustani'));
    await tapAndSettle(tester, find.widgetWithText(FilledButton, 'Odbaci'));

    expect(sendButton, findsNothing);
    expect(service.calls, isEmpty);
  });

  testWidgets('an empty dialog closes without a question', (tester) async {
    await openDialog(tester, completed());

    await tapAndSettle(tester, closeButton);

    expect(sendButton, findsNothing);
    expect(find.text('Odbaciti ocjenu?'), findsNothing);
  });

  testWidgets('a server refusal is shown in the dialog', (tester) async {
    final service = completed()
      ..failure = const ApiException('Ovaj plan ste već ocijenili.');
    await openDialog(tester, service);
    await tapAndSettle(tester, find.byTooltip('Ocjena 3 od 5'));

    await tapAndSettle(tester, sendButton);
    await tapAndSettle(tester, find.widgetWithText(FilledButton, 'Pošalji'));

    expect(find.text('Ovaj plan ste već ocijenili.'), findsOneWidget);
    expect(sendButton, findsOneWidget);
  });
}
