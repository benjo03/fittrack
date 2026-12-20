import 'package:fittrack_mobile/screens/client_plan_details_page.dart';
import 'package:fittrack_mobile/screens/client_plan_list_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

ClientPlanListItem item({
  String status = ClientPlanStatuses.pending,
  bool isPaid = true,
  double refunded = 0,
  DateTime? endDate,
}) => ClientPlanListItem(
  id: 7,
  planName: 'Snaga 5x5',
  trainerName: 'Amar Test',
  clientName: 'Lejla Test',
  status: status,
  isPaid: isPaid,
  amount: 29.9,
  refundedAmount: refunded,
  createdAt: DateTime.utc(2026, 12, 1, 8),
  startDate: endDate == null ? null : DateTime(2026, 1, 1),
  endDate: endDate,
);

/// Answers from memory and records the calls.
class FakeClientPlanService extends ClientPlanService {
  FakeClientPlanService(this.current)
    : super(ApiClient(baseUrl: 'http://api.test'));

  ClientPlanListItem current;
  final calls = <String>[];
  final statuses = <String?>[];
  ApiException? failure;
  final history = <ClientPlanStatusChange>[];

  ClientPlanDetails get _details =>
      ClientPlanDetails(item: current, history: history);

  PagedResult<ClientPlanListItem> _page(String? status) {
    statuses.add(status);
    final found = status == null || current.status == status
        ? [current]
        : <ClientPlanListItem>[];
    return PagedResult(
      items: found,
      page: 1,
      pageSize: 10,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<PagedResult<ClientPlanListItem>> listMine({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async => _page(status);

  @override
  Future<PagedResult<ClientPlanListItem>> listRequests({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async => _page(status);

  @override
  Future<ClientPlanDetails> details(int id) async => _details;

  Future<ClientPlanDetails> _change(String call, String status) async {
    final error = failure;
    if (error != null) {
      throw error;
    }
    calls.add(call);
    current = item(status: status, isPaid: false, refunded: 29.9);
    changed.value++;
    return _details;
  }

  @override
  Future<ClientPlanDetails> accept(int id) =>
      _change('accept', ClientPlanStatuses.confirmed);

  @override
  Future<ClientPlanDetails> reject(int id, String reason) =>
      _change('reject: $reason', ClientPlanStatuses.cancelled);

  @override
  Future<ClientPlanDetails> cancel(int id, String reason) =>
      _change('cancel: $reason', ClientPlanStatuses.cancelled);

  @override
  Future<ClientPlanDetails> complete(int id) =>
      _change('complete', ClientPlanStatuses.completed);
}

Future<void> pumpDetails(
  WidgetTester tester,
  FakeClientPlanService service, {
  required bool isTrainer,
}) async {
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
  navigatorKey.currentState!.push(
    MaterialPageRoute<void>(
      builder: (_) => ClientPlanDetailsPage(
        service: service,
        id: 7,
        title: 'Snaga 5x5',
        isTrainer: isTrainer,
      ),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> pumpList(
  WidgetTester tester,
  FakeClientPlanService service,
  ClientPlanListMode mode,
) async {
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      home: Scaffold(
        body: ClientPlanListScreen(service: service, mode: mode),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

bool isEnabled(WidgetTester tester, String label) {
  final button = tester.widget<OutlinedButton>(
    find.widgetWithText(OutlinedButton, label),
  );
  return button.onPressed != null;
}

void main() {
  group('list', () {
    testWidgets('a client sees the trainer, the status and the payment', (
      tester,
    ) async {
      final service = FakeClientPlanService(item());

      await pumpList(tester, service, ClientPlanListMode.client);

      expect(find.text('Snaga 5x5'), findsOneWidget);
      expect(find.text('Trener: Amar Test'), findsOneWidget);
      expect(find.text('Na čekanju'), findsWidgets);
      expect(find.text('Plaćeno: 29,90 KM'), findsOneWidget);
      expect(service.statuses.single, isNull);
    });

    testWidgets('a trainer starts with the pending requests of clients', (
      tester,
    ) async {
      final service = FakeClientPlanService(item());

      await pumpList(tester, service, ClientPlanListMode.trainer);

      expect(service.statuses.single, ClientPlanStatuses.pending);
      expect(find.text('Klijent: Lejla Test'), findsOneWidget);

      await tester.tap(find.widgetWithText(ChoiceChip, 'Potvrđen'));
      await tester.pumpAndSettle();

      expect(service.statuses.last, ClientPlanStatuses.confirmed);
      expect(find.text('Nema planova sa statusom „Potvrđen”.'), findsOneWidget);

      await tester.enterText(find.byType(TextField), 'xyz');
      await tester.pump(const Duration(milliseconds: 400));
      await tester.pumpAndSettle();

      expect(
        find.text('Nijedan zahtjev ne odgovara pretrazi.'),
        findsOneWidget,
      );
    });

    testWidgets('a refunded plan shows the refunded amount', (tester) async {
      final service = FakeClientPlanService(
        item(
          status: ClientPlanStatuses.cancelled,
          isPaid: false,
          refunded: 29.9,
        ),
      );

      await pumpList(tester, service, ClientPlanListMode.client);

      expect(find.text('Vraćeno: 29,90 KM'), findsOneWidget);
    });

    testWidgets('an empty list says why', (tester) async {
      final service = FakeClientPlanService(
        item(status: ClientPlanStatuses.cancelled),
      );

      await pumpList(tester, service, ClientPlanListMode.trainer);
      expect(
        find.text('Nema planova sa statusom „Na čekanju”.'),
        findsOneWidget,
      );

      await tester.tap(find.widgetWithText(ChoiceChip, 'Svi'));
      await tester.pumpAndSettle();
      expect(find.text('Snaga 5x5'), findsOneWidget);
    });

    testWidgets('the list reads again after a status change', (tester) async {
      final service = FakeClientPlanService(item());
      await pumpList(tester, service, ClientPlanListMode.client);
      final before = service.statuses.length;

      service.changed.value++;
      await tester.pumpAndSettle();

      expect(service.statuses.length, before + 1);
    });
  });

  group('details as trainer', () {
    testWidgets('accept asks first and then confirms', (tester) async {
      final service = FakeClientPlanService(item());
      await pumpDetails(tester, service, isTrainer: true);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Prihvati'));
      await tester.pumpAndSettle();
      expect(find.text('Prihvatanje zahtjeva'), findsOneWidget);
      await tester.tap(find.widgetWithText(TextButton, 'Otkaži'));
      await tester.pumpAndSettle();
      expect(service.calls, isEmpty);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Prihvati'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Prihvati'));
      await tester.pumpAndSettle();

      expect(service.calls, ['accept']);
      expect(
        find.text('Zahtjev je prihvaćen. Klijent je obaviješten e-mailom.'),
        findsOneWidget,
      );
      expect(
        find.text('Potvrđen'),
        findsNothing,
        reason: 'the fake is refunded',
      );
    });

    testWidgets('reject needs a reason and says that the client is refunded', (
      tester,
    ) async {
      final service = FakeClientPlanService(item());
      await pumpDetails(tester, service, isTrainer: true);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Odbij'));
      await tester.pumpAndSettle();
      expect(find.textContaining('29,90 KM'), findsWidgets);
      expect(find.textContaining('u cijelosti'), findsOneWidget);

      await tester.tap(find.widgetWithText(FilledButton, 'Odbij zahtjev'));
      await tester.pumpAndSettle();
      expect(find.text(Validators.reasonRequiredMessage), findsOneWidget);
      expect(service.calls, isEmpty);

      await tester.enterText(find.byType(TextFormField), 'Nemam mjesta.');
      await tester.tap(find.widgetWithText(FilledButton, 'Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(service.calls, ['reject: Nemam mjesta.']);
      expect(
        find.text('Zahtjev je odbijen. Klijentu je vraćen uplaćeni iznos.'),
        findsOneWidget,
      );
      expect(find.textContaining('Otkazan', findRichText: true), findsWidgets);
    });

    testWidgets('a server message is shown under the reason field', (
      tester,
    ) async {
      final service = FakeClientPlanService(item())
        ..failure = const ApiException(
          'Razlog može imati najviše 1000 znakova.',
          fieldErrors: {
            'reason': ['Razlog može imati najviše 1000 znakova.'],
          },
        );
      await pumpDetails(tester, service, isTrainer: true);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Odbij'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField), 'Razlog.');
      await tester.tap(find.widgetWithText(FilledButton, 'Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(
        find.text('Razlog može imati najviše 1000 znakova.'),
        findsOneWidget,
      );
    });

    testWidgets(
      'a decided request has its decision buttons disabled with a reason',
      (tester) async {
        final service = FakeClientPlanService(
          item(
            status: ClientPlanStatuses.cancelled,
            isPaid: false,
            refunded: 29.9,
          ),
        );
        await pumpDetails(tester, service, isTrainer: true);

        expect(isEnabled(tester, 'Prihvati'), isFalse);
        expect(isEnabled(tester, 'Odbij'), isFalse);
        expect(isEnabled(tester, 'Otkaži plan'), isFalse);
        expect(find.byTooltip('Zahtjev je već obrađen.'), findsNWidgets(2));
        expect(find.byTooltip('Plan je već otkazan.'), findsWidgets);
      },
    );

    testWidgets('a confirmed plan can be cancelled by the trainer', (
      tester,
    ) async {
      final service = FakeClientPlanService(
        item(status: ClientPlanStatuses.confirmed, endDate: DateTime(2099)),
      );
      await pumpDetails(tester, service, isTrainer: true);

      expect(isEnabled(tester, 'Prihvati'), isFalse);
      expect(isEnabled(tester, 'Otkaži plan'), isTrue);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Otkaži plan'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField), 'Povreda.');
      await tester.tap(find.widgetWithText(FilledButton, 'Otkaži plan'));
      await tester.pumpAndSettle();

      expect(service.calls, ['cancel: Povreda.']);
      expect(
        find.text('Plan je otkazan. Uplaćeni iznos je vraćen.'),
        findsOneWidget,
      );
    });
  });

  group('details as client', () {
    testWidgets('the client has no accept or reject', (tester) async {
      final service = FakeClientPlanService(item());
      await pumpDetails(tester, service, isTrainer: false);

      expect(find.text('Prihvati'), findsNothing);
      expect(find.text('Odbij'), findsNothing);
      expect(find.text('Otkaži plan'), findsOneWidget);
    });

    testWidgets('an unpaid plan is cancelled without a refund', (tester) async {
      final service = FakeClientPlanService(item(isPaid: false));
      await pumpDetails(tester, service, isTrainer: false);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Otkaži plan'));
      await tester.pumpAndSettle();
      expect(
        find.textContaining('Plan nije plaćen, pa povrat nije potreban.'),
        findsOneWidget,
      );
      await tester.enterText(find.byType(TextFormField), 'Predomislio sam se.');
      await tester.tap(find.widgetWithText(FilledButton, 'Otkaži plan'));
      await tester.pumpAndSettle();

      expect(find.text('Plan je otkazan.'), findsOneWidget);
    });

    testWidgets('complete is disabled with the date until the plan has ended', (
      tester,
    ) async {
      final service = FakeClientPlanService(
        item(
          status: ClientPlanStatuses.confirmed,
          endDate: DateTime(2099, 3, 5),
        ),
      );
      await pumpDetails(tester, service, isTrainer: false);

      expect(isEnabled(tester, 'Završi plan'), isFalse);
      expect(
        find.byTooltip('Plan se može završiti tek nakon 05.03.2099.'),
        findsOneWidget,
      );
    });

    testWidgets('complete asks first and works after the end date', (
      tester,
    ) async {
      final service = FakeClientPlanService(
        item(status: ClientPlanStatuses.confirmed, endDate: DateTime(2020)),
      );
      await pumpDetails(tester, service, isTrainer: false);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Završi plan'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Završi plan'));
      await tester.pumpAndSettle();

      expect(service.calls, ['complete']);
      expect(find.text('Plan je označen kao završen.'), findsOneWidget);
    });

    testWidgets('a refused change shows the server message', (tester) async {
      final service =
          FakeClientPlanService(
              item(
                status: ClientPlanStatuses.confirmed,
                endDate: DateTime(2020),
              ),
            )
            ..failure = const ApiException(
              'Status plana je u međuvremenu promijenjen.',
            );
      await pumpDetails(tester, service, isTrainer: false);

      await tester.tap(find.widgetWithText(OutlinedButton, 'Završi plan'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Završi plan'));
      await tester.pumpAndSettle();

      expect(
        find.text('Status plana je u međuvremenu promijenjen.'),
        findsOneWidget,
      );
    });

    testWidgets(
      'the history shows who, when and why, and the page has Back and X',
      (tester) async {
        final service =
            FakeClientPlanService(
                item(
                  status: ClientPlanStatuses.cancelled,
                  isPaid: false,
                  refunded: 29.9,
                ),
              )
              ..history.add(
                ClientPlanStatusChange(
                  fromStatus: ClientPlanStatuses.pending,
                  toStatus: ClientPlanStatuses.cancelled,
                  changedByName: 'Admin Test',
                  changedByRole: AppRoles.admin,
                  changedAt: DateTime.utc(2026, 12, 2, 10),
                  reason: 'Zahtjev klijenta.',
                ),
              );
        await pumpDetails(tester, service, isTrainer: false);

        expect(find.text('Na čekanju → Otkazan'), findsOneWidget);
        expect(
          find.textContaining('Admin Test (administrator)'),
          findsOneWidget,
        );
        expect(
          find.textContaining('Razlog: Zahtjev klijenta.'),
          findsOneWidget,
        );
        expect(find.byTooltip('Nazad'), findsOneWidget);
        expect(find.byTooltip('Zatvori'), findsOneWidget);
        expect(
          find.textContaining('Vraćeno 29,90 KM', findRichText: true),
          findsOneWidget,
        );
      },
    );
  });
}
