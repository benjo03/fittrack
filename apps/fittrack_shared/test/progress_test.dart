import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  final urls = <Uri>[];

  ProgressService serviceAnswering(Object body) {
    urls.clear();
    return ProgressService(
      ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          urls.add(request.url);
          return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
        }),
      )..token = 'secret',
    );
  }

  test('weight is read with the target of the goal', () async {
    final service = serviceAnswering({
      'points': [
        {'date': '2026-12-01', 'weightKg': 82.45},
        {'date': '2026-12-02', 'weightKg': 82},
      ],
      'targetWeightKg': 75.5,
      'targetDate': '2027-03-01',
    });

    final progress = await service.weight(4);

    expect(urls.single.toString(), 'http://api.test/progress/weight?weeks=4');
    expect(progress.points.map((p) => p.weightKg), [82.45, 82.0]);
    expect(progress.points.first.date, DateTime(2026, 12));
    expect(progress.targetWeightKg, 75.5);
    expect(progress.targetDate, DateTime(2027, 3));
  });

  test('weight without a target has none', () async {
    final service = serviceAnswering({
      'points': <Object>[],
      'targetWeightKg': null,
      'targetDate': null,
    });

    final progress = await service.weight(12);

    expect(progress.points, isEmpty);
    expect(progress.targetWeightKg, isNull);
    expect(progress.targetDate, isNull);
  });

  test('volume is read per week, which ends on Sunday', () async {
    final service = serviceAnswering({
      'weeks': [
        {
          'weekStart': '2026-12-28',
          'muscleGroups': [
            {'muscleGroupName': 'Grudi', 'volumeKg': 1200},
          ],
        },
      ],
    });

    final week = (await service.volume(26)).single;

    expect(urls.single.query, 'weeks=26');
    expect(week.weekStart, DateTime(2026, 12, 28));
    expect(week.weekEnd, DateTime(2027, 1, 3));
    expect(week.muscleGroups.single.volumeKg, 1200);
  });

  test('records are read page by page', () async {
    final service = serviceAnswering({
      'items': [
        {
          'exerciseName': 'Potisak',
          'muscleGroupName': 'Grudi',
          'imageUrl': null,
          'maxWeightKg': 100,
          'maxReps': 12,
          'bestSetVolumeKg': 960.5,
        },
      ],
      'page': 2,
      'pageSize': 20,
      'totalCount': 21,
      'totalPages': 2,
    });

    final result = await service.records(page: 2, pageSize: 20);

    expect(urls.single.query, 'page=2&pageSize=20');
    expect(result.totalCount, 21);
    expect(result.items.single.bestSetVolumeKg, 960.5);
  });
}
