import 'dart:convert';
import 'dart:typed_data';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.BaseRequest> requests;
  late Map<String, String> bodies;

  ExerciseService serviceAnswering(
    http.Response Function(http.BaseRequest request) answer, {
    String? token = 'secret',
  }) {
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
    )..token = token;
    return ExerciseService(client);
  }

  const exerciseJson = {
    'id': 4,
    'name': 'Čučanj',
    'muscleGroupId': 1,
    'muscleGroupName': 'Noge',
    'equipmentTypeId': 2,
    'equipmentTypeName': 'Šipka',
    'description': null,
    'imageUrl': '/exercises/4/image?v=abc',
    'isCustom': false,
    'canEdit': true,
    'planUsageCount': 2,
  };

  http.Response json(Object body, [int status = 200]) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), status);

  test('list sends paging and every filter and reads the page', () async {
    final service = serviceAnswering(
      (_) => json({
        'items': [exerciseJson],
        'page': 2,
        'pageSize': 10,
        'totalCount': 11,
        'totalPages': 2,
      }),
    );

    final result = await service.list(
      page: 2,
      pageSize: 10,
      filter: const ExerciseFilter(
        search: ' čuč ',
        muscleGroupId: 1,
        equipmentTypeId: 2,
      ),
    );

    final query = requests.single.url.queryParameters;
    expect(requests.single.url.path, '/exercises');
    expect(query['page'], '2');
    expect(query['pageSize'], '10');
    expect(query['search'], 'čuč');
    expect(query['muscleGroupId'], '1');
    expect(query['equipmentTypeId'], '2');
    expect(result.items.single.name, 'Čučanj');
    expect(result.items.single.isInUse, isTrue);
    expect(result.items.single.canEdit, isTrue);
  });

  test('list leaves out filters that are not set', () async {
    final service = serviceAnswering(
      (_) => json({
        'items': <Object>[],
        'page': 1,
        'pageSize': 10,
        'totalCount': 0,
        'totalPages': 0,
      }),
    );

    await service.list(page: 1, pageSize: 10);

    expect(requests.single.url.queryParameters.keys, ['page', 'pageSize']);
  });

  test('create and update send the exercise as JSON', () async {
    final service = serviceAnswering((_) => json(exerciseJson));

    await service.create(
      name: 'Čučanj',
      muscleGroupId: 1,
      equipmentTypeId: 2,
      description: 'Opis',
    );
    await service.update(
      4,
      name: 'Čučanj',
      muscleGroupId: 1,
      equipmentTypeId: 2,
    );

    expect(requests[0].method, 'POST');
    expect(jsonDecode(bodies['POST /exercises']!), {
      'name': 'Čučanj',
      'muscleGroupId': 1,
      'equipmentTypeId': 2,
      'description': 'Opis',
    });
    expect(requests[1].method, 'PUT');
    expect(requests[1].url.path, '/exercises/4');
  });

  test('delete calls the exercise route', () async {
    final service = serviceAnswering((_) => http.Response('', 204));

    await service.delete(4);

    expect(requests.single.method, 'DELETE');
    expect(requests.single.url.path, '/exercises/4');
  });

  test(
    'uploadImage sends the file field with the type of its extension',
    () async {
      final service = serviceAnswering((_) => json(exerciseJson));

      await service.uploadImage(4, fileName: 'Slika.JPG', bytes: [1, 2, 3]);

      final request = requests.single;
      expect(request.url.path, '/exercises/4/image');
      expect(request.headers['Authorization'], 'Bearer secret');
      expect(
        request.headers['content-type'],
        startsWith('multipart/form-data'),
      );
      final body = bodies['POST /exercises/4/image']!;
      expect(body, contains('name="file"'));
      expect(body, contains('filename="Slika.JPG"'));
      expect(body.toLowerCase(), contains('content-type: image/jpeg'));
    },
  );

  test('uploadImage refuses an extension the API does not accept', () async {
    final service = serviceAnswering((_) => json(exerciseJson));

    await expectLater(
      service.uploadImage(4, fileName: 'x.svg', bytes: [1]),
      throwsA(
        isA<ApiException>().having(
          (error) => error.message,
          'message',
          ImageFormats.unsupportedMessage,
        ),
      ),
    );
    expect(requests, isEmpty);
  });

  test('imageBytes sends the token and loads one address only once', () async {
    final service = serviceAnswering(
      (_) => http.Response.bytes([9, 8, 7], 200),
    );

    final first = await service.imageBytes('/exercises/4/image?v=a');
    final second = await service.imageBytes('/exercises/4/image?v=a');

    expect(first, Uint8List.fromList([9, 8, 7]));
    expect(second, first);
    expect(requests, hasLength(1));
    expect(requests.single.headers['Authorization'], 'Bearer secret');

    await service.imageBytes('/exercises/4/image?v=b');
    expect(requests, hasLength(2));
  });

  test('a failed image load is not cached', () async {
    var calls = 0;
    final service = serviceAnswering((_) {
      calls++;
      return calls == 1
          ? http.Response('', 404)
          : http.Response.bytes([1], 200);
    });

    await expectLater(
      service.imageBytes('/exercises/4/image?v=a'),
      throwsA(isA<ApiException>()),
    );
    final bytes = await service.imageBytes('/exercises/4/image?v=a');

    expect(bytes, Uint8List.fromList([1]));
    expect(calls, 2);
  });

  test('the image cache drops the oldest address past its limit', () async {
    final service = serviceAnswering((_) => http.Response.bytes([1], 200));

    for (var i = 0; i <= ExerciseService.maxCachedImages; i++) {
      await service.imageBytes('/exercises/$i/image');
    }
    final loaded = requests.length;
    await service.imageBytes('/exercises/1/image');
    expect(requests.length, loaded);

    await service.imageBytes('/exercises/0/image');
    expect(requests.length, loaded + 1);
  });

  test('a 401 on an image logs out like any other call', () async {
    var loggedOut = 0;
    final client =
        ApiClient(
            baseUrl: 'http://api.test',
            httpClient: MockClient((_) async => http.Response('', 401)),
          )
          ..token = 'secret'
          ..onUnauthorized = () => loggedOut++;

    await expectLater(
      ExerciseService(client).imageBytes('/exercises/1/image'),
      throwsA(isA<ApiException>()),
    );

    expect(loggedOut, 1);
    expect(client.token, isNull);
  });
}
