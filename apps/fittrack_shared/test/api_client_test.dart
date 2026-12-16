import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

ApiClient clientReturning(int status, String body) => ApiClient(
  baseUrl: 'http://api.test/',
  httpClient: MockClient(
    (_) async => http.Response.bytes(utf8.encode(body), status),
  ),
);

Matcher throwsApi(String message) =>
    throwsA(isA<ApiException>().having((e) => e.message, 'message', message));

void main() {
  test('server detail and field errors are kept', () async {
    final client = clientReturning(
      400,
      jsonEncode({
        'title': 'Neispravan zahtjev.',
        'detail': 'Pogrešno korisničko ime ili lozinka.',
        'errors': {
          'username': ['Polje je obavezno.'],
        },
      }),
    );

    await expectLater(
      client.postObject('/auth/login', {}),
      throwsA(
        isA<ApiException>()
            .having(
              (e) => e.message,
              'message',
              'Pogrešno korisničko ime ili lozinka.',
            )
            .having((e) => e.fieldErrors['username'], 'username', [
              'Polje je obavezno.',
            ]),
      ),
    );
  });

  test('a body that is not ProblemDetails gives the generic message', () async {
    await expectLater(
      clientReturning(502, '<html></html>').getObject('/users/me'),
      throwsApi(ApiException.genericMessage),
    );
  });

  test('a connection failure says the server is unavailable', () async {
    final client = ApiClient(
      baseUrl: 'http://api.test',
      httpClient: MockClient((_) async => throw http.ClientException('down')),
    );

    await expectLater(
      client.getObject('/users/me'),
      throwsApi(ApiException.unreachableMessage),
    );
  });

  test('parallel 401 responses report the lost session once', () async {
    final client = clientReturning(401, '{}')..token = 'old';
    var calls = 0;
    client.onUnauthorized = () => calls++;

    await Future.wait([
      for (var i = 0; i < 3; i++)
        expectLater(
          client.getObject('/users/me'),
          throwsA(isA<ApiException>()),
        ),
    ]);

    expect(calls, 1);
    expect(client.token, isNull);
  });

  test('a 401 without a token does not report a lost session', () async {
    final client = clientReturning(401, '{}');
    var calls = 0;
    client.onUnauthorized = () => calls++;

    await expectLater(
      client.postObject('/auth/login', {}),
      throwsA(isA<ApiException>()),
    );

    expect(calls, 0);
  });

  test('a page is read with its items', () {
    final page = PagedResult.fromJson({
      'items': [
        {'name': 'a'},
      ],
      'page': 1,
      'pageSize': 20,
      'totalCount': 1,
      'totalPages': 1,
    }, (item) => item['name'] as String);

    expect(page.items, ['a']);
    expect(page.totalCount, 1);
  });
}
