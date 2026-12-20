import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.Request> requests;

  ApiClient clientAnswering(http.Response response) {
    requests = [];
    return ApiClient(
      baseUrl: 'http://api.test',
      httpClient: MockClient((request) async {
        requests.add(request);
        return response;
      }),
    );
  }

  http.Response json(Object body, [int status = 200]) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), status);

  const verificationJson = {
    'id': 7,
    'trainerName': 'Amar Test',
    'username': 'trainer1',
    'email': 'trainer1@example.com',
    'bio': 'Iskustvo.',
    'status': 'Rejected',
    'submittedAt': '2026-12-01T08:00:00Z',
    'reviewedByName': 'Admin Test',
    'reviewedAt': '2026-12-02T09:30:00Z',
    'rejectionReason': 'Nedostaju dokazi.',
  };

  const userJson = {
    'id': 3,
    'username': 'client1',
    'firstName': 'Kemal',
    'lastName': 'Novi',
    'email': 'kemal@example.com',
    'role': 'Client',
    'isActive': true,
    'createdAt': '2026-12-01T08:00:00Z',
  };

  group('TrainerVerificationService', () {
    test('list sends status, paging and the trimmed search', () async {
      final service = TrainerVerificationService(
        clientAnswering(
          json({
            'items': [verificationJson],
            'page': 1,
            'pageSize': 10,
            'totalCount': 1,
            'totalPages': 1,
          }),
        ),
      );

      final result = await service.list(
        page: 1,
        pageSize: 10,
        status: TrainerVerificationStatuses.rejected,
        search: ' amar ',
      );

      expect(requests.single.url.path, '/trainer-verifications');
      expect(requests.single.url.queryParameters, {
        'page': '1',
        'pageSize': '10',
        'status': 'Rejected',
        'search': 'amar',
      });
      expect(result.items.single.rejectionReason, 'Nedostaju dokazi.');
      expect(result.items.single.reviewedAt, DateTime.utc(2026, 12, 2, 9, 30));
    });

    test('details reads one request by its id', () async {
      final service = TrainerVerificationService(
        clientAnswering(json(verificationJson)),
      );

      final request = await service.details(7);

      expect(requests.single.method, 'GET');
      expect(requests.single.url.path, '/trainer-verifications/7');
      expect(request.username, isNotEmpty);
    });

    test('reject sends the reason and verify posts to its route', () async {
      final service = TrainerVerificationService(
        clientAnswering(json(verificationJson)),
      );

      await service.reject(7, 'Nedostaju dokazi.');
      await service.verify(7);

      expect(requests[0].url.path, '/trainer-verifications/7/reject');
      expect(jsonDecode(requests[0].body), {'reason': 'Nedostaju dokazi.'});
      expect(requests[1].url.path, '/trainer-verifications/7/verify');
    });

    test(
      'a refused rejection keeps the server message and the field',
      () async {
        final service = TrainerVerificationService(
          clientAnswering(
            json({
              'title': 'Neispravan zahtjev.',
              'errors': {
                'reason': ['Razlog odbijanja je obavezan.'],
              },
            }, 400),
          ),
        );

        await expectLater(
          service.reject(7, ''),
          throwsA(
            isA<ApiException>().having(
              (error) => error.fieldErrors['reason'],
              'reason',
              ['Razlog odbijanja je obavezan.'],
            ),
          ),
        );
      },
    );
  });

  group('AdminUserService', () {
    test('list sends the search and the role filter', () async {
      final service = AdminUserService(
        clientAnswering(
          json({
            'items': [userJson],
            'page': 1,
            'pageSize': 10,
            'totalCount': 1,
            'totalPages': 1,
          }),
        ),
      );

      final result = await service.list(
        page: 1,
        pageSize: 10,
        search: 'kem',
        role: AppRoles.client,
      );

      expect(requests.single.url.path, '/users');
      expect(requests.single.url.queryParameters['role'], 'Client');
      expect(requests.single.url.queryParameters['search'], 'kem');
      expect(result.items.single.fullName, 'Kemal Novi');
      expect(result.items.single.isActive, isTrue);
    });

    test('list without a role does not send the parameter', () async {
      final service = AdminUserService(
        clientAnswering(
          json({
            'items': <Object>[],
            'page': 1,
            'pageSize': 10,
            'totalCount': 0,
            'totalPages': 0,
          }),
        ),
      );

      await service.list(page: 1, pageSize: 10);

      expect(requests.single.url.queryParameters.containsKey('role'), isFalse);
    });

    test('changePassword accepts an answer without content', () async {
      final service = AdminUserService(clientAnswering(http.Response('', 204)));

      await service.changePassword(
        3,
        newPassword: 'Nova1234',
        confirmPassword: 'Nova1234',
      );

      expect(requests.single.method, 'PUT');
      expect(requests.single.url.path, '/users/3/password');
      expect(jsonDecode(requests.single.body), {
        'newPassword': 'Nova1234',
        'confirmPassword': 'Nova1234',
      });
    });

    test('setActive posts to activate or deactivate', () async {
      final service = AdminUserService(clientAnswering(json(userJson)));

      await service.setActive(3, isActive: false);
      await service.setActive(3, isActive: true);

      expect(requests[0].url.path, '/users/3/deactivate');
      expect(requests[1].url.path, '/users/3/activate');
    });
  });

  group('validators and formatting', () {
    test('the rejection reason is required and limited', () {
      expect(
        Validators.rejectionReason('  '),
        Validators.rejectionReasonRequiredMessage,
      );
      expect(
        Validators.rejectionReason('a' * 1001),
        Validators.rejectionReasonTooLongMessage,
      );
      expect(Validators.rejectionReason('Razlog'), isNull);
    });

    test('the optional bio may be empty but not too long', () {
      expect(Validators.optionalBio(''), isNull);
      expect(Validators.optionalBio('a' * 1001), Validators.bioMessage);
    });

    test('a server time without a zone is read as UTC', () {
      expect(
        parseServerTime('2026-12-19T20:35:28.7387452'),
        DateTime.utc(2026, 12, 19, 20, 35, 28, 738, 745),
      );
      expect(
        parseServerTime('2026-12-02T09:30:00Z'),
        DateTime.utc(2026, 12, 2, 9, 30),
      );
      expect(
        parseServerTime('2026-12-02T09:30:00+01:00'),
        DateTime.utc(2026, 12, 2, 8, 30),
      );
    });

    test('formatDateTime pads every part', () {
      final value = DateTime(2026, 1, 2, 3, 4);

      expect(formatDateTime(value), '02.01.2026. 03:04');
    });
  });
}
