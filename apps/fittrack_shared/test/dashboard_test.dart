import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  const body = {
    'totalRevenue': 130,
    'activePlans': 2,
    'trainers': 3,
    'clients': 4,
    'monthlyRevenue': [
      {'year': 2026, 'month': 11, 'revenue': 0},
      {'year': 2026, 'month': 12, 'revenue': 130.5},
    ],
    'topTrainers': [
      {'trainerName': 'Amar Trener', 'revenue': 130.5, 'soldPlans': 2},
    ],
    'generatedAt': '2026-12-23T10:05:00Z',
  };

  test(
    'reads the dashboard and asks for the period and a fresh read',
    () async {
      final requests = <String>[];
      final service = DashboardService(
        ApiClient(
          baseUrl: 'http://api.test',
          httpClient: MockClient((request) async {
            requests.add('${request.url.path}?${request.url.query}');
            return http.Response(jsonEncode(body), 200);
          }),
        ),
      );

      final dashboard = await service.load(months: 6);
      await service.load(months: 24, refresh: true);

      expect(requests, [
        '/dashboard?months=6',
        '/dashboard?months=24&refresh=true',
      ]);
      expect(dashboard.totalRevenue, 130);
      expect(dashboard.activePlans, 2);
      expect(dashboard.trainers, 3);
      expect(dashboard.clients, 4);
      expect(dashboard.monthlyRevenue.last.revenue, 130.5);
      expect(dashboard.topTrainers.single.trainerName, 'Amar Trener');
      expect(dashboard.topTrainers.single.soldPlans, 2);
      expect(dashboard.generatedAt, DateTime.utc(2026, 12, 23, 10, 5));
    },
  );
}
