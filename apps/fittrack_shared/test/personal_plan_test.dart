import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

Map<String, dynamic> personalJson() => {
  'id': 4,
  'name': 'Moj plan',
  'description': null,
  'splitTypeId': 1,
  'splitTypeName': 'Push Pull Legs',
  'createdAt': '2026-12-03T10:00:00',
  'workouts': <Map<String, dynamic>>[],
};

PlanDraft validPersonalDraft() => PlanDraft(
  name: 'Moj plan',
  splitTypeId: 1,
  isPersonal: true,
  workouts: [
    PlanWorkoutDraft(
      name: 'Dan A',
      exercises: [
        PlanExerciseDraft(
          exerciseId: 5,
          exerciseName: 'Čučanj',
          muscleGroupName: 'Noge',
          imageUrl: null,
          sets: [PlanSetDraft(targetReps: 8)],
        ),
      ],
    ),
  ],
);

void main() {
  group('personal PlanDraft', () {
    test('reads a response without weeks, price or publishing', () {
      final draft = PlanDraft.fromJson(personalJson(), isPersonal: true);

      expect(draft.isPersonal, isTrue);
      expect(draft.durationWeeks, isNull);
      expect(draft.price, isNull);
      expect(draft.isPublished, isFalse);
    });

    test('sends no weeks and no price', () {
      final json = validPersonalDraft().toJson();

      expect(json.containsKey('durationWeeks'), isFalse);
      expect(json.containsKey('price'), isFalse);
      expect(json['name'], 'Moj plan');
    });

    test('a trainer draft still sends weeks and price', () {
      final json = PlanDraft(durationWeeks: 8, price: 9.99).toJson();

      expect(json['durationWeeks'], 8);
      expect(json['price'], 9.99);
    });

    test('the validator does not ask a personal plan for weeks or price', () {
      expect(PlanDraftValidator.validate(validPersonalDraft()), isEmpty);
      final trainer = PlanDraft(
        name: 'Plan',
        splitTypeId: 1,
        workouts: validPersonalDraft().workouts,
      );
      expect(
        PlanDraftValidator.validate(trainer).keys,
        containsAll(['durationWeeks', 'price']),
      );
    });
  });

  group('PersonalPlanService', () {
    late List<http.Request> requests;
    late PersonalPlanService service;

    setUp(() {
      requests = [];
      service = PersonalPlanService(
        ApiClient(
          baseUrl: 'http://api.test',
          httpClient: MockClient((request) async {
            requests.add(request);
            final isList =
                request.method == 'GET' &&
                request.url.path == '/personal-plans';
            final body = isList
                ? {
                    'items': [
                      {
                        'id': 4,
                        'name': 'Moj plan',
                        'splitTypeName': 'Push Pull Legs',
                        'workoutCount': 2,
                        'createdAt': '2026-12-03T10:00:00',
                      },
                    ],
                    'page': 1,
                    'pageSize': 10,
                    'totalCount': 1,
                    'totalPages': 1,
                  }
                : personalJson();
            return request.method == 'DELETE'
                ? http.Response('', 204)
                : http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
          }),
        ),
      );
    });

    test('is a personal store and lists with search and paging', () async {
      final page = await service.list(page: 2, pageSize: 10, search: ' noge ');

      expect(service.isPersonal, isTrue);
      expect(requests.single.url.path, '/personal-plans');
      expect(requests.single.url.queryParameters, {
        'page': '2',
        'pageSize': '10',
        'search': 'noge',
      });
      expect(page.items.single.name, 'Moj plan');
      expect(page.items.single.createdAt.isUtc, isTrue);
    });

    test('creates, updates, reads and deletes through its own route', () async {
      final draft = validPersonalDraft();

      final created = await service.create(draft);
      await service.update(4, draft);
      await service.get(4);
      await service.delete(4);

      expect(created.isPersonal, isTrue);
      expect(
        requests.map((request) => '${request.method} ${request.url.path}'),
        [
          'POST /personal-plans',
          'PUT /personal-plans/4',
          'GET /personal-plans/4',
          'DELETE /personal-plans/4',
        ],
      );
      expect(jsonDecode(requests.first.body).containsKey('price'), isFalse);
    });

    test('a list row without the needed fields is an error', () {
      expect(
        () => PersonalPlanListItem.fromJson({'id': 1}),
        throwsA(isA<ApiException>()),
      );
    });
  });

  test('a trainer plan service is not personal', () {
    expect(
      PlanService(ApiClient(baseUrl: 'http://api.test')).isPersonal,
      isFalse,
    );
  });
}
