import 'dart:async';

import 'package:fittrack_desktop/screens/dashboard_screen.dart';
import 'package:fittrack_desktop/widgets/revenue_chart.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

Dashboard dashboard({double revenue = 130}) => Dashboard(
  totalRevenue: 500,
  activePlans: 2,
  trainers: 3,
  clients: 4,
  monthlyRevenue: [
    const MonthlyRevenue(year: 2026, month: 11, revenue: 0),
    MonthlyRevenue(year: 2026, month: 12, revenue: revenue),
  ],
  topTrainers: revenue == 0
      ? const []
      : [
          TopTrainer(
            trainerName: 'Amar Trener',
            revenue: revenue,
            soldPlans: 2,
          ),
        ],
  generatedAt: DateTime.utc(2026, 12, 23, 10, 5),
);

class FakeDashboardService extends DashboardService {
  FakeDashboardService() : super(ApiClient(baseUrl: 'http://api.test'));

  final calls = <(int, bool)>[];
  Dashboard result = dashboard();
  String? failure;
  Completer<void>? gate;

  @override
  Future<Dashboard> load({required int months, bool refresh = false}) async {
    calls.add((months, refresh));
    await gate?.future;
    final message = failure;
    if (message != null) {
      throw ApiException(message);
    }
    return result;
  }
}

Future<void> pumpScreen(
  WidgetTester tester,
  FakeDashboardService service,
) async {
  tester.view.physicalSize = const Size(1200, 900);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(MaterialApp(home: DashboardScreen(service: service)));
  await tester.pump();
}

void main() {
  testWidgets('shows the totals, the chart and the best trainers', (
    tester,
  ) async {
    final service = FakeDashboardService();
    await pumpScreen(tester, service);

    expect(service.calls, [(12, false)]);
    expect(find.text('500,00 KM'), findsOneWidget);
    for (final title in [
      'Ukupan prihod',
      'Aktivni planovi',
      'Treneri',
      'Klijenti',
    ]) {
      expect(find.text(title), findsOneWidget);
    }
    expect(find.byType(RevenueChart), findsOneWidget);
    expect(find.byTooltip('12/2026: 130,00 KM'), findsOneWidget);
    expect(find.text('Amar Trener'), findsOneWidget);
    expect(find.text('Prodanih planova: 2'), findsOneWidget);
    expect(find.textContaining('Podaci od '), findsOneWidget);
  });

  testWidgets('another period is read again, without skipping the cache', (
    tester,
  ) async {
    final service = FakeDashboardService();
    await pumpScreen(tester, service);

    await tester.tap(find.text('Zadnjih 12 mjeseci'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zadnjih 6 mjeseci').last);
    await tester.pumpAndSettle();

    expect(service.calls, [(12, false), (6, false)]);
  });

  testWidgets('refresh asks for a fresh read and is disabled while loading', (
    tester,
  ) async {
    final service = FakeDashboardService();
    await pumpScreen(tester, service);
    service.gate = Completer<void>();

    await tester.tap(find.text('Osvježi'));
    await tester.pump();

    expect(service.calls.last, (12, true));
    expect(find.byTooltip(DashboardScreen.loadingReason), findsOneWidget);
    await tester.tap(find.text('Osvježi'));
    expect(service.calls, hasLength(2));

    service.gate!.complete();
    await tester.pump();
    expect(find.byTooltip(DashboardScreen.loadingReason), findsNothing);
  });

  testWidgets('a period without revenue says so', (tester) async {
    final service = FakeDashboardService()..result = dashboard(revenue: 0);
    await pumpScreen(tester, service);

    expect(find.byType(RevenueChart), findsNothing);
    expect(find.text(DashboardScreen.noRevenueMessage), findsNWidgets(2));
    expect(find.text('500,00 KM'), findsOneWidget);
  });

  testWidgets('a server error is shown and can be retried', (tester) async {
    final service = FakeDashboardService()..failure = 'Server nije dostupan.';
    await pumpScreen(tester, service);

    expect(find.text('Server nije dostupan.'), findsOneWidget);

    service.failure = null;
    await tester.tap(find.text('Pokušaj ponovo'));
    await tester.pump();

    expect(find.text('500,00 KM'), findsOneWidget);
    expect(find.text('Server nije dostupan.'), findsNothing);
  });

  test('the axis ends at a round number', () {
    expect(RevenueChart.axisTop(0), 1);
    expect(RevenueChart.axisTop(9), 10);
    expect(RevenueChart.axisTop(130), 200);
    expect(RevenueChart.axisTop(500), 500);
    expect(RevenueChart.axisTop(501), 1000);
  });
}
