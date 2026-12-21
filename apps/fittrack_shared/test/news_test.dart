import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.BaseRequest> requests;
  late Map<String, String> bodies;

  NewsService serviceAnswering(
    http.Response Function(http.BaseRequest request) answer,
  ) {
    requests = [];
    bodies = {};
    final client = ApiClient(
      baseUrl: 'http://api.test',
      httpClient: MockClient.streaming((request, bodyStream) async {
        requests.add(request);
        bodies['${request.method} ${request.url.path}'] = utf8.decode(
          await bodyStream.toBytes(),
          allowMalformed: true,
        );
        final response = answer(request);
        return http.StreamedResponse(
          Stream.value(response.bodyBytes),
          response.statusCode,
          headers: response.headers,
        );
      }),
    )..token = 'secret';
    return NewsService(client);
  }

  http.Response json(Object body, [int status = 200]) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), status);

  const detailsJson = {
    'id': 7,
    'title': 'Naslov',
    'content': 'Tekst',
    'imageUrl': '/news/7/image?v=abc',
    'publishedAt': '2026-12-21T13:30:00Z',
    'isScheduled': false,
    'authorName': 'Adnan Begić',
  };

  test('list sends paging and the trimmed search and reads the page', () async {
    final service = serviceAnswering(
      (_) => json({
        'items': [
          {
            'id': 7,
            'title': 'Naslov',
            'excerpt': 'Početak…',
            'imageUrl': null,
            'publishedAt': '2026-12-21T13:30:00',
            'isScheduled': true,
          },
        ],
        'page': 2,
        'pageSize': 10,
        'totalCount': 11,
        'totalPages': 2,
      }),
    );

    final result = await service.list(page: 2, pageSize: 10, search: ' vij ');

    expect(requests.single.url.path, '/news');
    expect(requests.single.url.queryParameters, {
      'page': '2',
      'pageSize': '10',
      'search': 'vij',
    });
    expect(result.totalPages, 2);
    expect(result.items.single.title, 'Naslov');
    expect(result.items.single.isScheduled, isTrue);
    // A time without a zone is read as UTC.
    expect(result.items.single.publishedAt.isUtc, isTrue);
    expect(result.items.single.publishedAt.hour, 13);
  });

  test('details reads the full text and the author', () async {
    final service = serviceAnswering((_) => json(detailsJson));

    final details = await service.details(7);

    expect(requests.single.url.path, '/news/7');
    expect(details.content, 'Tekst');
    expect(details.authorName, 'Adnan Begić');
  });

  test('a picked local time is sent as the same moment in UTC', () async {
    final service = serviceAnswering((_) => json(detailsJson, 201));
    final picked = DateTime(2026, 12, 21, 15, 30);

    await service.create(
      title: 'Naslov',
      content: 'Tekst',
      publishedAt: picked,
    );

    final body = jsonDecode(bodies['POST /news']!) as Map<String, dynamic>;
    final sent = body['publishedAt'] as String;
    expect(sent, endsWith('Z'));
    expect(DateTime.parse(sent).isAtSameMomentAs(picked), isTrue);
    expect(DateTime.parse(sent).isUtc, isTrue);
  });

  test('a time that is already UTC is not shifted again', () async {
    final service = serviceAnswering((_) => json(detailsJson));

    await service.update(
      7,
      title: 'Naslov',
      content: 'Tekst',
      publishedAt: DateTime.utc(2026, 12, 21, 13, 30),
    );

    final body = jsonDecode(bodies['PUT /news/7']!) as Map<String, dynamic>;
    expect(DateTime.parse(body['publishedAt'] as String).hour, 13);
    expect(body['publishedAt'], endsWith('Z'));
  });

  test('delete and upload use the news routes', () async {
    final service = serviceAnswering(
      (request) => request.method == 'DELETE'
          ? http.Response('', 204)
          : json(detailsJson),
    );

    await service.delete(7);
    final details = await service.uploadImage(
      7,
      fileName: 'a.PNG',
      bytes: const [1, 2, 3],
    );

    expect(requests.map((r) => '${r.method} ${r.url.path}'), [
      'DELETE /news/7',
      'POST /news/7/image',
    ]);
    expect(details.imageUrl, '/news/7/image?v=abc');
    await expectLater(
      service.uploadImage(7, fileName: 'a.svg', bytes: const [1]),
      throwsA(isA<ApiException>()),
    );
  });

  group('validators', () {
    test('title is required and limited to 200 characters', () {
      expect(NewsValidators.title(null), NewsValidators.titleRequiredMessage);
      expect(NewsValidators.title('   '), NewsValidators.titleRequiredMessage);
      expect(NewsValidators.title('a' * 200), isNull);
      expect(NewsValidators.title('a' * 201), NewsValidators.titleMessage);
    });

    test('content is required and limited to 10000 characters', () {
      expect(NewsValidators.content(''), NewsValidators.contentRequiredMessage);
      expect(NewsValidators.content('a' * 10000), isNull);
      expect(
        NewsValidators.content('a' * 10001),
        NewsValidators.contentMessage,
      );
    });

    test('the publish time must be chosen', () {
      expect(
        NewsValidators.publishedAt(null),
        NewsValidators.publishedAtMessage,
      );
      expect(NewsValidators.publishedAt(DateTime.now()), isNull);
    });

    test('limits and messages equal the API', () {
      final messages = File('../../src/FitTrack.Api/Constants/NewsMessages.cs')
          .readAsStringSync();
      final lengths = File('../../src/FitTrack.Api/Constants/FieldLengths.cs')
          .readAsStringSync();
      String message(String name) =>
          RegExp('public const string $name = "(.+)";')
              .firstMatch(messages)![1]!;
      int length(String name) => int.parse(
        RegExp('public const int $name = (\\d+);').firstMatch(lengths)![1]!,
      );

      expect(NewsValidators.titleMaxLength, length('Title'));
      expect(NewsValidators.contentMaxLength, length('NewsContent'));
      expect(NewsValidators.titleRequiredMessage, message('TitleRequired'));
      expect(NewsValidators.titleMessage, message('TitleLength'));
      expect(NewsValidators.contentRequiredMessage, message('ContentRequired'));
      expect(NewsValidators.contentMessage, message('ContentLength'));
      expect(NewsValidators.publishedAtMessage, message('PublishedAtRequired'));
    });
  });
}
