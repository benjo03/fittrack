import 'package:fittrack_desktop/screens/client_plans_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

ClientPlanListItem item(
  int id, {
  String status = ClientPlanStatuses.confirmed,
  bool isPaid = true,
  double refunded = 0,
}) => ClientPlanListItem(
  id: id,
  planName: 'Snaga 5x5 $id',
  trainerName: 'Amar Test',
  clientName: 'Lejla Test',
  status: status,
  isPaid: isPaid,
  amount: 29.9,
  refundedAmount: refunded,
  createdAt: DateTime.utc(2026, 12, 1, 8),
  startDate: DateTime(2026, 12, 2),
  endDate: DateTime(2026, 12, 15),
);

class FakeClientPlanService extends ClientPlanService {
  FakeClientPlanService() : super(ApiClient(baseUrl: 'http://api.test'));

  final items = <ClientPlanListItem>[
    item(1),
    item(
      2,
      status: ClientPlanStatuses.cancelled,
      isPaid: false,
      refunded: 29.9,
    ),
    item(3, status: ClientPlanStatuses.pending, isPaid: false),
  ];
  final queries = <(String?, String, int)>[];
  final cancelled = <(int, String)>[];
  ApiException? cancelFailure;

  @override
  Future<PagedResult<ClientPlanListItem>> listAll({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async {
    queries.add((status, search, page));
    final found = items
        .where((value) => status == null || value.status == status)
        .where((value) => value.clientName.contains(search))
        .toList();
    return PagedResult(
      items: found,
      page: page,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<ClientPlanDetails> details(int id) async => ClientPlanDetails(
    item: items.firstWhere((value) => value.id == id),
    history: [
      ClientPlanStatusChange(
        fromStatus: ClientPlanStatuses.pending,
        toStatus: ClientPlanStatuses.cancelled,
        changedByName: 'Admin Test',
        changedByRole: AppRoles.admin,
        changedAt: DateTime.utc(2026, 12, 2, 10),
        reason: 'Zahtjev klijenta.',
      ),
    ],
  );

  @override
  Future<ClientPlanDetails> cancel(int id, String reason) async {
    final failure = cancelFailure;
    if (failure != null) {
      throw failure;
    }
    cancelled.add((id, reason));
    final index = items.indexWhere((value) => value.id == id);
    items[index] = item(
      id,
      status: ClientPlanStatuses.cancelled,
      isPaid: false,
      refunded: 29.9,
    );
    return details(id);
  }
}

Future<void> pumpScreen(
  WidgetTester tester,
  FakeClientPlanService service,
) async {
  tester.view.physicalSize = const Size(1400, 900);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: ClientPlansScreen(service: service),
    ),
  );
  await tester.pumpAndSettle();
}

bool isEnabled(WidgetTester tester, Finder row, String label) {
  final button = tester.widget<OutlinedButton>(
    find.descendant(
      of: row,
      matching: find.widgetWithText(OutlinedButton, label),
    ),
  );
  return button.onPressed != null;
}

void main() {
  testWidgets('the list shows client, trainer, status and money without ids', (
    tester,
  ) async {
    final service = FakeClientPlanService();

    await pumpScreen(tester, service);

    expect(find.textContaining('Snaga 5x5 1 · Potvrđen'), findsOneWidget);
    expect(
      find.textContaining('Klijent: Lejla Test · Trener: Amar Test'),
      findsWidgets,
    );
    expect(find.textContaining('Plaćeno 29,90 KM'), findsOneWidget);
    expect(find.textContaining('Vraćeno 29,90 KM'), findsOneWidget);
    expect(find.textContaining('Nije plaćeno'), findsOneWidget);
    expect(find.textContaining('02.12.2026. – 15.12.2026.'), findsWidgets);
    expect(service.queries.single, (null, '', 1));
  });

  testWidgets('search and the status filter go to the server', (tester) async {
    final service = FakeClientPlanService();
    await pumpScreen(tester, service);

    await tester.enterText(find.byType(TextField), 'Lejla');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    expect(service.queries.last, (null, 'Lejla', 1));

    await tester.tap(find.byType(DropdownButtonFormField<String?>));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Otkazan').last);
    await tester.pumpAndSettle();

    expect(service.queries.last, (ClientPlanStatuses.cancelled, 'Lejla', 1));
    expect(find.textContaining('Snaga 5x5 2'), findsOneWidget);
    expect(find.textContaining('Snaga 5x5 1'), findsNothing);
  });

  testWidgets('a search without a result says so', (tester) async {
    final service = FakeClientPlanService();
    await pumpScreen(tester, service);

    await tester.enterText(find.byType(TextField), 'xyz');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();

    expect(
      find.text('Nijedan plan klijenta ne odgovara pretrazi.'),
      findsOneWidget,
    );
  });

  testWidgets('cancel is disabled for a closed plan and says why', (
    tester,
  ) async {
    final service = FakeClientPlanService();
    await pumpScreen(tester, service);

    final open = find.byKey(const ValueKey('client-plan-1'));
    final closed = find.byKey(const ValueKey('client-plan-2'));
    expect(isEnabled(tester, open, 'Otkaži'), isTrue);
    expect(isEnabled(tester, closed, 'Otkaži'), isFalse);
    expect(find.byTooltip('Plan je već otkazan.'), findsOneWidget);
  });

  testWidgets('cancel needs a reason, says the refund and updates the list', (
    tester,
  ) async {
    final service = FakeClientPlanService();
    await pumpScreen(tester, service);

    await tester.tap(
      find.descendant(
        of: find.byKey(const ValueKey('client-plan-1')),
        matching: find.text('Otkaži'),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.textContaining('29,90 KM bit će vraćen'), findsOneWidget);

    await tester.tap(find.widgetWithText(FilledButton, 'Otkaži plan'));
    await tester.pumpAndSettle();
    expect(find.text(Validators.reasonRequiredMessage), findsOneWidget);
    expect(service.cancelled, isEmpty);

    await tester.enterText(find.byType(TextFormField), 'Zahtjev klijenta.');
    await tester.tap(find.widgetWithText(FilledButton, 'Otkaži plan'));
    await tester.pumpAndSettle();

    expect(service.cancelled, [(1, 'Zahtjev klijenta.')]);
    expect(
      find.text(
        'Plan „Snaga 5x5 1” je otkazan. Klijentu je vraćen uplaćeni iznos.',
      ),
      findsOneWidget,
    );
    expect(find.textContaining('Snaga 5x5 1 · Otkazan'), findsOneWidget);
  });

  testWidgets('a refused cancel keeps the dialog with the server message', (
    tester,
  ) async {
    final service = FakeClientPlanService()
      ..cancelFailure = const ApiException(
        'Status plana je u međuvremenu promijenjen. Osvježite prikaz i pokušajte ponovo.',
      );
    await pumpScreen(tester, service);

    await tester.tap(
      find.descendant(
        of: find.byKey(const ValueKey('client-plan-1')),
        matching: find.text('Otkaži'),
      ),
    );
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField), 'Zahtjev klijenta.');
    await tester.tap(find.widgetWithText(FilledButton, 'Otkaži plan'));
    await tester.pumpAndSettle();

    expect(find.textContaining('u međuvremenu promijenjen'), findsOneWidget);
    expect(find.byType(AlertDialog), findsOneWidget);
  });

  testWidgets('the history shows who, when and why', (tester) async {
    final service = FakeClientPlanService();
    await pumpScreen(tester, service);

    await tester.tap(
      find.descendant(
        of: find.byKey(const ValueKey('client-plan-2')),
        matching: find.text('Historija'),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Historija: Snaga 5x5 2'), findsOneWidget);
    expect(find.text('Na čekanju → Otkazan'), findsOneWidget);
    expect(find.textContaining('Admin Test'), findsOneWidget);
    expect(find.textContaining('Razlog: Zahtjev klijenta.'), findsOneWidget);

    await tester.tap(find.byTooltip('Zatvori'));
    await tester.pumpAndSettle();
    expect(find.byType(AlertDialog), findsNothing);
  });
}
