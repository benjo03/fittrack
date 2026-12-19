import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.Request> requests;

  ReferenceDataService serviceAnswering(http.Response response) {
    requests = [];
    return ReferenceDataService(
      ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          requests.add(request);
          return response;
        }),
      ),
      '/muscle-groups',
    );
  }

  const itemJson = {'id': 4, 'name': 'Noge', 'usageCount': 2};

  test(
    'list sends paging and the trimmed search, and reads the page',
    () async {
      final service = serviceAnswering(
        http.Response.bytes(
          utf8.encode(
            jsonEncode({
              'items': [itemJson],
              'page': 2,
              'pageSize': 15,
              'totalCount': 16,
              'totalPages': 2,
            }),
          ),
          200,
        ),
      );

      final result = await service.list(
        page: 2,
        pageSize: 15,
        search: ' no ge ',
      );

      expect(requests.single.method, 'GET');
      expect(requests.single.url.path, '/muscle-groups');
      expect(requests.single.url.queryParameters, {
        'page': '2',
        'pageSize': '15',
        'search': 'no ge',
      });
      expect(result.items.single.name, 'Noge');
      expect(result.items.single.isInUse, isTrue);
      expect(result.totalPages, 2);
    },
  );

  test('list leaves the search out when it is blank', () async {
    final service = serviceAnswering(
      http.Response(
        jsonEncode({
          'items': <Object>[],
          'page': 1,
          'pageSize': 15,
          'totalCount': 0,
          'totalPages': 0,
        }),
        200,
      ),
    );

    await service.list(page: 1, pageSize: 15, search: '   ');

    expect(requests.single.url.queryParameters.containsKey('search'), isFalse);
  });

  test('create, update and delete use POST, PUT and DELETE', () async {
    var service = serviceAnswering(http.Response(jsonEncode(itemJson), 201));
    await service.create('Noge');
    expect(requests.single.method, 'POST');
    expect(jsonDecode(requests.single.body), {'name': 'Noge'});

    service = serviceAnswering(http.Response(jsonEncode(itemJson), 200));
    final updated = await service.update(4, 'Noge');
    expect(requests.single.method, 'PUT');
    expect(requests.single.url.path, '/muscle-groups/4');
    expect(updated.id, 4);

    service = serviceAnswering(http.Response('', 204));
    await service.delete(4);
    expect(requests.single.method, 'DELETE');
    expect(requests.single.url.path, '/muscle-groups/4');
  });

  test('the server message of a blocked delete is kept', () async {
    final service = serviceAnswering(
      http.Response.bytes(
        utf8.encode(
          jsonEncode({
            'title': 'Zahtjev je u sukobu s trenutnim stanjem.',
            'detail': 'Mišićna grupa se ne može obrisati.',
          }),
        ),
        409,
      ),
    );

    await expectLater(
      service.delete(4),
      throwsA(
        isA<ApiException>().having(
          (e) => e.message,
          'message',
          'Mišićna grupa se ne može obrisati.',
        ),
      ),
    );
  });

  group('referenceName validator', () {
    test('rejects empty and whitespace-only names', () {
      expect(
        Validators.referenceName(null),
        Validators.referenceNameRequiredMessage,
      );
      expect(
        Validators.referenceName('   '),
        Validators.referenceNameRequiredMessage,
      );
    });

    test('allows 100 characters after trimming and rejects 101', () {
      expect(Validators.referenceName(' ${'a' * 100} '), isNull);
      expect(
        Validators.referenceName('a' * 101),
        Validators.referenceNameTooLongMessage,
      );
    });
  });

  test('listAll reads the unpaged options for dropdowns', () async {
    final service = serviceAnswering(
      http.Response.bytes(
        utf8.encode(
          jsonEncode([
            {'id': 1, 'name': 'Noge'},
            {'id': 2, 'name': 'Leđa'},
          ]),
        ),
        200,
      ),
    );

    final options = await service.listAll();

    expect(requests.single.url.path, '/muscle-groups/all');
    expect(options.map((option) => option.name), ['Noge', 'Leđa']);
    expect(options.first.id, 1);
  });
}
