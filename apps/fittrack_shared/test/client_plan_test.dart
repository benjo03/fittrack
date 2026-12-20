import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

Map<String, dynamic> listJson({
  String status = 'Pending',
  String? endDate,
  num refunded = 0,
}) => {
  'id': 7,
  'planName': 'Snaga 5x5',
  'trainerName': 'Amar Test',
  'clientName': 'Lejla Test',
  'status': status,
  'isPaid': true,
  'amount': 29.9,
  'currency': 'bam',
  'refundedAmount': refunded,
  'startDate': endDate == null ? null : '2026-01-01',
  'endDate': endDate,
  'createdAt': '2026-12-01T08:00:00',
};

void main() {
  group('ClientPlanStatuses', () {
    test('the names equal the ones of the server enum', () {
      final source = File(
        '../../src/FitTrack.Api/Entities/Enums/ClientPlanStatus.cs',
      ).readAsStringSync();

      for (final status in ClientPlanStatuses.all) {
        expect(source, contains(status));
      }
    });

    test('every status has a Bosnian label', () {
      expect(
        ClientPlanStatuses.label(ClientPlanStatuses.pending),
        'Na čekanju',
      );
      expect(
        ClientPlanStatuses.label(ClientPlanStatuses.confirmed),
        'Potvrđen',
      );
      expect(ClientPlanStatuses.label(ClientPlanStatuses.cancelled), 'Otkazan');
      expect(ClientPlanStatuses.label(ClientPlanStatuses.completed), 'Završen');
    });
  });

  group('ClientPlanListItem', () {
    test('reads a row and treats the server time as UTC', () {
      final item = ClientPlanListItem.fromJson(
        listJson(endDate: '2026-01-14', refunded: 29.9),
      );

      expect(item.planName, 'Snaga 5x5');
      expect(item.createdAt.isUtc, isTrue);
      expect(item.endDate, DateTime(2026, 1, 14));
      expect(item.isRefunded, isTrue);
    });

    test('a response without the needed fields is an error', () {
      expect(
        () => ClientPlanListItem.fromJson({'id': 1}),
        throwsA(isA<ApiException>()),
      );
    });

    test('a plan can be completed only after its last day', () {
      final now = DateTime.now().toUtc();
      final today = DateTime.utc(now.year, now.month, now.day);
      String day(DateTime value) => value.toIso8601String().substring(0, 10);

      final ended = ClientPlanListItem.fromJson(
        listJson(endDate: day(today.subtract(const Duration(days: 1)))),
      );
      final lastDay = ClientPlanListItem.fromJson(
        listJson(endDate: day(today)),
      );
      final noDates = ClientPlanListItem.fromJson(listJson());

      expect(ended.canCompleteToday, isTrue);
      expect(lastDay.canCompleteToday, isFalse);
      expect(noDates.canCompleteToday, isFalse);
    });
  });

  group('Validators.reason', () {
    test('a reason is required and limited', () {
      expect(Validators.reason('  '), Validators.reasonRequiredMessage);
      expect(Validators.reason(null), Validators.reasonRequiredMessage);
      expect(
        Validators.reason('a' * (Validators.reasonMaxLength + 1)),
        Validators.reasonTooLongMessage,
      );
      expect(Validators.reason('Povreda.'), isNull);
      expect(Validators.reason('a' * Validators.reasonMaxLength), isNull);
    });

    test('the limit equals the one of the server', () {
      final source = File('../../src/FitTrack.Api/Constants/FieldLengths.cs')
          .readAsStringSync();

      expect(source, contains('Reason = ${Validators.reasonMaxLength}'));
    });
  });

  group('formatDate', () {
    test('a date has two digit day and month and a final dot', () {
      expect(formatDate(DateTime(2026, 1, 5)), '05.01.2026.');
    });
  });

  group('ClientPlanService', () {
    late List<http.Request> requests;
    late ClientPlanService service;

    setUp(() {
      requests = [];
      service = ClientPlanService(
        ApiClient(
          baseUrl: 'http://api.test',
          httpClient: MockClient((request) async {
            requests.add(request);
            final body =
                request.url.path.endsWith('/7') || request.method == 'POST'
                ? {...listJson(status: 'Cancelled'), 'history': []}
                : {
                    'items': [listJson()],
                    'page': 1,
                    'pageSize': 10,
                    'totalCount': 1,
                    'totalPages': 1,
                  };
            return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
          }),
        ),
      );
    });

    test(
      'each list calls its own route with page, status and search',
      () async {
        await service.listMine(page: 2, pageSize: 10, status: 'Pending');
        await service.listRequests(page: 1, pageSize: 10, search: ' Lejla ');
        await service.listAll(page: 1, pageSize: 10);

        expect(requests[0].url.path, '/client-plans/mine');
        expect(requests[0].url.queryParameters, {
          'page': '2',
          'pageSize': '10',
          'status': 'Pending',
        });
        expect(requests[1].url.path, '/client-plans/requests');
        expect(requests[1].url.queryParameters['search'], 'Lejla');
        expect(requests[2].url.path, '/client-plans');
        expect(requests[2].url.queryParameters.containsKey('status'), isFalse);
      },
    );

    test('a status change posts the reason and raises the notifier', () async {
      var raised = 0;
      service.changed.addListener(() => raised++);

      await service.reject(7, 'Nemam mjesta.');
      await service.cancel(7, 'Povreda.');
      await service.accept(7);
      await service.complete(7);

      expect(requests.map((request) => request.url.path), [
        '/client-plans/7/reject',
        '/client-plans/7/cancel',
        '/client-plans/7/accept',
        '/client-plans/7/complete',
      ]);
      expect(jsonDecode(requests[0].body), {'reason': 'Nemam mjesta.'});
      expect(jsonDecode(requests[1].body), {'reason': 'Povreda.'});
      expect(jsonDecode(requests[2].body), isEmpty);
      expect(raised, 4);
    });

    test('details reads the history', () async {
      final details = await service.details(7);

      expect(details.item.status, 'Cancelled');
      expect(details.history, isEmpty);
    });
  });
}
