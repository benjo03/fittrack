import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

Map<String, dynamic> page(
  List<Object> items, {
  int? totalCount,
  int pages = 1,
}) => {
  'items': items,
  'page': 1,
  'pageSize': 100,
  'totalCount': totalCount ?? items.length,
  'totalPages': pages,
};

(ReportService, List<String>) service(
  Map<String, dynamic> Function(Uri url) respond,
) {
  final requests = <String>[];
  final client = ApiClient(
    baseUrl: 'http://api.test',
    httpClient: MockClient((request) async {
      requests.add('${request.url.path}?${request.url.query}');
      return http.Response(jsonEncode(respond(request.url)), 200);
    }),
  );
  return (ReportService(client), requests);
}

String serverFile(String path) =>
    File('../../src/FitTrack.Api/$path').readAsStringSync();

void main() {
  final from = DateTime(2026, 1, 1);
  final to = DateTime(2026, 3, 31);

  test('reads every page of the revenue report', () async {
    final (reports, requests) = service(
      (url) => {
        'rows': page(
          [
            {
              'year': 2026,
              'month': int.parse(url.queryParameters['page']!),
              'trainerName': 'Amar Trener',
              'revenue': 10.5,
              'soldPlans': 1,
            },
          ],
          totalCount: 2,
          pages: 2,
        ),
        'totalRevenue': 21,
        'totalSoldPlans': 2,
        'generatedAt': '2026-04-01T10:00:00Z',
      },
    );

    final report = await reports.revenue(from: from, to: to, trainerId: 7);

    expect(requests, [
      '/reports/revenue?from=2026-01-01&to=2026-03-31&trainerId=7&page=1&pageSize=100',
      '/reports/revenue?from=2026-01-01&to=2026-03-31&trainerId=7&page=2&pageSize=100',
    ]);
    expect(report.rows.map((row) => row.month), [1, 2]);
    expect(report.totalRevenue, 21);
    expect(report.totalSoldPlans, 2);
    expect(report.generatedAt, DateTime.utc(2026, 4, 1, 10));
  });

  test('reads the activity report and leaves out an empty search', () async {
    final (reports, requests) = service(
      (_) => {
        'rows': page([
          {
            'clientName': 'Ana Test',
            'username': 'ana',
            'isActive': false,
            'completedWorkouts': 3,
            'healthLogs': 4,
            'plansInPeriod': 1,
          },
        ]),
        'totalCompletedWorkouts': 3,
        'totalHealthLogs': 4,
        'totalPlansInPeriod': 1,
        'generatedAt': '2026-04-01T10:00:00Z',
      },
    );

    final report = await reports.userActivity(from: from, to: to, search: ' ');
    await reports.userActivity(from: from, to: to, search: ' ana ');

    expect(requests.first, isNot(contains('search')));
    expect(requests.last, contains('search=ana&'));
    expect(report.rows.single.username, 'ana');
    expect(report.rows.single.isActive, isFalse);
    expect(report.totalPlansInPeriod, 1);
  });

  test('a report above the row cap is refused after the first page', () async {
    Map<String, dynamic> withRows(int count) => {
      'rows': page(const [], totalCount: count),
      'totalRevenue': 0,
      'totalSoldPlans': 0,
      'generatedAt': '2026-04-01T10:00:00Z',
    };
    final (tooLong, requests) = service((_) => withRows(1001));
    final (atCap, _) = service((_) => withRows(1000));

    await expectLater(
      tooLong.revenue(from: from, to: to),
      throwsA(
        isA<ApiException>().having(
          (error) => error.message,
          'message',
          'Izvještaj ima previše redova. Suzite parametre.',
        ),
      ),
    );
    expect(requests, hasLength(1));
    expect((await atCap.revenue(from: from, to: to)).rows, isEmpty);
  });

  test('the period rules match the server', () {
    final limits = serverFile('Constants/ReportLimits.cs');
    expect(
      limits,
      contains('MaxPeriodMonths = ${ReportValidators.maxPeriodMonths};'),
    );
    expect(limits, contains('MaxRows = ${ReportValidators.maxRows};'));
    final messages = serverFile('Constants/ReportMessages.cs');
    for (final message in [
      ReportValidators.fromRequiredMessage,
      ReportValidators.toRequiredMessage,
      ReportValidators.dateOrderMessage,
      ReportValidators.periodTooLongMessage,
    ]) {
      expect(messages, contains(message.replaceAll('"', r'\"')));
    }
  });

  test('a period may be 24 months long and no longer', () {
    String? check(DateTime from, DateTime to) => ReportValidators.to(from, to);

    expect(check(DateTime(2024, 3, 1), DateTime(2026, 2, 28)), isNull);
    expect(
      check(DateTime(2024, 3, 1), DateTime(2026, 3, 1)),
      ReportValidators.periodTooLongMessage,
    );
    // 29.02.2024. plus 24 months is 28.02.2026., as on the server.
    expect(check(DateTime(2024, 2, 29), DateTime(2026, 2, 27)), isNull);
    expect(
      check(DateTime(2024, 2, 29), DateTime(2026, 2, 28)),
      ReportValidators.periodTooLongMessage,
    );
    expect(check(DateTime(2026, 3, 2), DateTime(2026, 3, 2)), isNull);
    expect(
      check(DateTime(2026, 3, 2), DateTime(2026, 3, 1)),
      ReportValidators.dateOrderMessage,
    );
    expect(ReportValidators.from(null), ReportValidators.fromRequiredMessage);
    expect(
      ReportValidators.to(DateTime(2026), null),
      ReportValidators.toRequiredMessage,
    );
  });
}
