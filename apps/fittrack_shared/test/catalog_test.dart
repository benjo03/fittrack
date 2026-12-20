import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

String serverFile(String name) =>
    File('../../src/FitTrack.Api/$name').readAsStringSync();

void main() {
  group('RepsFormat', () {
    test('a fixed number has no range', () {
      expect(RepsFormat.format(10, null), '10');
    });

    test('a range is written from-to', () {
      expect(RepsFormat.format(8, 12), '8-12');
    });

    test('an upper limit equal to the lower one is a fixed number', () {
      expect(RepsFormat.format(10, 10), '10');
    });

    test('the limits of the range are kept', () {
      expect(RepsFormat.format(1, 100), '1-100');
    });
  });

  group('RatingFormat', () {
    test('no reviews means no rating yet', () {
      expect(RatingFormat.text(null, 0), 'Još nema ocjena');
      expect(RatingFormat.text(null, 3), 'Još nema ocjena');
      expect(RatingFormat.text(4.5, 0), 'Još nema ocjena');
    });

    test('the average has a decimal comma and the count a Bosnian plural', () {
      expect(RatingFormat.text(4.5, 1), '4,5 (1 ocjena)');
      expect(RatingFormat.text(4.0, 2), '4,0 (2 ocjene)');
      expect(RatingFormat.text(3.3, 5), '3,3 (5 ocjena)');
      expect(RatingFormat.text(3.3, 12), '3,3 (12 ocjena)');
      expect(RatingFormat.text(3.3, 21), '3,3 (21 ocjena)');
      expect(RatingFormat.text(3.3, 22), '3,3 (22 ocjene)');
    });
  });

  test('a price is written with a decimal comma and the currency label', () {
    expect(PriceFormat.format(29.9), '29,90 KM');
    expect(PriceFormat.currencyLabel, 'KM');
  });

  group('filter validators', () {
    test('weeks may be empty, otherwise 1 to 52', () {
      expect(PlanValidators.optionalWeeks(''), isNull);
      expect(PlanValidators.optionalWeeks('1'), isNull);
      expect(PlanValidators.optionalWeeks('53'), PlanValidators.weeksMessage);
      expect(PlanValidators.optionalWeeks('x'), PlanValidators.weeksMessage);
    });

    test('a price may be empty or 0 up to the plan maximum', () {
      expect(PlanValidators.optionalPrice(''), isNull);
      expect(PlanValidators.optionalPrice('0'), isNull);
      expect(PlanValidators.optionalPrice('9999,99'), isNull);
      expect(
        PlanValidators.optionalPrice('10000'),
        PlanValidators.filterPriceMessage,
      );
      expect(
        PlanValidators.optionalPrice('1,999'),
        PlanValidators.priceDecimalsMessage,
      );
      expect(
        PlanValidators.optionalPrice('abc'),
        PlanValidators.filterPriceMessage,
      );
    });

    test('from above to is refused with the API messages', () {
      expect(
        PlanValidators.weeksOrder('8', '4'),
        PlanValidators.weeksRangeMessage,
      );
      expect(PlanValidators.weeksOrder('4', '4'), isNull);
      expect(PlanValidators.weeksOrder('', '4'), isNull);
      expect(
        PlanValidators.priceOrder('20,50', '10'),
        PlanValidators.priceRangeMessage,
      );
      expect(PlanValidators.priceOrder('10', '10'), isNull);
      expect(PlanValidators.priceOrder('10', ''), isNull);
    });

    test('the range messages equal the API', () {
      final source = serverFile('Constants/PlanMessages.cs');
      String message(String name) =>
          RegExp('public const string $name = "(.+)";').firstMatch(source)![1]!;
      expect(PlanValidators.weeksRangeMessage, message('WeeksRange'));
      expect(PlanValidators.priceRangeMessage, message('PriceRange'));
    });
  });

  test('the sort values equal the API enum', () {
    final source = serverFile('Dtos/Plans/PlanSort.cs');
    final members = RegExp(
      r'^\s+(\w+),\s*$',
      multiLine: true,
    ).allMatches(source.substring(source.indexOf('{'))).map((m) => m[1]);
    expect(PlanSort.values.map((sort) => sort.apiValue), members.toList());
  });

  test('the catalog filter fields equal the API filter', () {
    final source = serverFile('Dtos/Plans/CatalogFilter.cs');
    final properties = RegExp(r'public \S+ (\w+) \{ get; init; \}')
        .allMatches(source)
        .map((m) => m[1]!.toLowerCase())
        .toSet();
    const filter = CatalogFilter(
      search: 'a',
      splitTypeId: 1,
      minWeeks: 1,
      maxWeeks: 2,
      minPrice: 1,
      maxPrice: 2,
      trainerId: 3,
    );
    final sent =
        filter
            .toQuery(page: 1, pageSize: 10)
            .keys
            .map((key) => key.toLowerCase())
            .toSet()
          ..removeAll(['page', 'pagesize']);
    expect(sent, properties);
  });

  group('CatalogFilter', () {
    test('sends only what is set, with the sort', () {
      expect(const CatalogFilter().toQuery(page: 1, pageSize: 10), {
        'page': '1',
        'pageSize': '10',
        'sort': 'Newest',
      });
      final query = const CatalogFilter(
        search: ' push ',
        splitTypeId: 2,
        minWeeks: 4,
        maxPrice: 20.5,
        sort: PlanSort.priceAscending,
      ).toQuery(page: 2, pageSize: 10);
      expect(query['search'], 'push');
      expect(query['splitTypeId'], '2');
      expect(query['minWeeks'], '4');
      expect(query['maxPrice'], '20.5');
      expect(query.containsKey('minPrice'), isFalse);
      expect(query['sort'], 'PriceAscending');
    });

    test('clearing the sheet filters keeps search, trainer and sort', () {
      const filter = CatalogFilter(
        search: 'a',
        splitTypeId: 2,
        minWeeks: 4,
        trainerId: 7,
        sort: PlanSort.rating,
      );
      expect(filter.hasSheetFilters, isTrue);
      final cleared = filter.copyWith(clearSheetFilters: true);
      expect(cleared.hasSheetFilters, isFalse);
      expect(cleared.search, 'a');
      expect(cleared.trainerId, 7);
      expect(cleared.sort, PlanSort.rating);
    });
  });

  group('models and service', () {
    late List<http.BaseRequest> requests;

    PlanCatalogService serviceAnswering(Object body) {
      requests = [];
      final client = ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          requests.add(request);
          return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
        }),
      )..token = 'secret';
      return PlanCatalogService(client);
    }

    const cardJson = {
      'id': 4,
      'name': 'Push Pull Legs',
      'description': null,
      'splitTypeName': 'PPL',
      'durationWeeks': 8,
      'price': 29.9,
      'imageUrl': null,
      'trainerId': 7,
      'trainerName': 'Amar Test',
      'workoutCount': 3,
      'averageRating': null,
      'reviewCount': 0,
      'isPaid': false,
      'createdAt': '2026-12-20T10:00:00Z',
    };

    test('list sends the filter and reads the cards', () async {
      final service = serviceAnswering({
        'items': [cardJson],
        'page': 1,
        'pageSize': 10,
        'totalCount': 1,
        'totalPages': 1,
      });

      final result = await service.list(
        page: 1,
        pageSize: 10,
        filter: const CatalogFilter(minWeeks: 4, sort: PlanSort.rating),
      );

      expect(requests.single.url.path, '/plan-catalog');
      expect(requests.single.url.queryParameters['minWeeks'], '4');
      expect(requests.single.url.queryParameters['sort'], 'Rating');
      expect(result.items.single.trainerName, 'Amar Test');
      expect(result.items.single.averageRating, isNull);
    });

    test('a preview has exercises and no sets', () async {
      final service = serviceAnswering({
        ...cardJson,
        'isPreview': true,
        'workouts': [
          {
            'id': 1,
            'name': 'Push',
            'order': 1,
            'exerciseCount': 1,
            'exercises': [
              {
                'id': 5,
                'exerciseId': 9,
                'exerciseName': 'Potisak',
                'muscleGroupName': 'Grudi',
                'exerciseImageUrl': '/exercises/9/image?v=a',
                'order': 1,
                'sets': null,
              },
            ],
          },
        ],
      });

      final details = await service.details(4);

      expect(requests.single.url.path, '/plans/4');
      expect(details.trainerId, 7);
      final exercise = details.workouts.single.exercises.single;
      expect(exercise.name, 'Potisak');
      expect(exercise.muscleGroupName, 'Grudi');
      expect(exercise.imageUrl, isNotNull);
      expect(exercise.sets, isNull);
    });

    test('the cards and the details carry the paid flag', () async {
      final cards = serviceAnswering({
        'items': [
          {...cardJson, 'isPaid': true},
        ],
        'page': 1,
        'pageSize': 10,
        'totalCount': 1,
        'totalPages': 1,
      });
      final page = await cards.list(page: 1, pageSize: 10);
      expect(page.items.single.isPaid, isTrue);

      final details = await serviceAnswering({
        ...cardJson,
        'isPaid': true,
        'workouts': <Object>[],
      }).details(4);
      expect(details.isPaid, isTrue);
    });

    test(
      'a purchase sends only the plan and reads the payment sheet data',
      () async {
        final service = serviceAnswering({
          'clientPlanId': 11,
          'paymentId': 12,
          'clientSecret': 'secret-value',
          'publishableKey': 'pk_test_x',
          'amount': 29.9,
          'currency': 'bam',
        });

        final session = await service.purchase(4);

        final request = requests.single as http.Request;
        expect(request.method, 'POST');
        expect(request.url.path, '/client-plans');
        expect(jsonDecode(request.body), {'planId': 4});
        expect(session.paymentId, 12);
        expect(session.clientSecret, 'secret-value');
        expect(session.publishableKey, 'pk_test_x');
        expect(session.amount, 29.9);
      },
    );

    test('verifying a payment posts to its verify route', () async {
      final service = serviceAnswering({
        'paymentId': 12,
        'clientPlanId': 11,
        'status': 'Completed',
        'isPaid': true,
      });

      final result = await service.verifyPayment(12);

      expect(requests.single.method, 'POST');
      expect(requests.single.url.path, '/payments/12/verify');
      expect(result.isPaid, isTrue);
      expect(result.status, 'Completed');
    });

    test('only a paid verify tells the plan lists to read again', () async {
      final unpaid = serviceAnswering({
        'paymentId': 12,
        'clientPlanId': 11,
        'status': 'Pending',
        'isPaid': false,
      });
      var notified = 0;
      unpaid.paymentsCompleted.addListener(() => notified++);
      await unpaid.verifyPayment(12);
      expect(notified, 0);

      final paid = serviceAnswering({
        'paymentId': 12,
        'clientPlanId': 11,
        'status': 'Completed',
        'isPaid': true,
      });
      paid.paymentsCompleted.addListener(() => notified++);
      await paid.verifyPayment(12);
      expect(notified, 1);
    });

    test('sets are read with the range and the warm-up flag', () {
      final exercise = PlanDetailsExercise.fromJson({
        'exerciseName': 'Potisak',
        'muscleGroupName': 'Grudi',
        'exerciseImageUrl': null,
        'sets': [
          {
            'setType': 'WarmUp',
            'targetReps': 12,
            'targetRepsMax': null,
            'targetRir': null,
          },
          {
            'setType': 'Normal',
            'targetReps': 8,
            'targetRepsMax': 12,
            'targetRir': 2,
          },
        ],
      });
      final sets = exercise.sets!;
      expect(sets[0].isWarmUp, isTrue);
      expect(
        RepsFormat.format(sets[0].targetReps, sets[0].targetRepsMax),
        '12',
      );
      expect(
        RepsFormat.format(sets[1].targetReps, sets[1].targetRepsMax),
        '8-12',
      );
    });

    test('a trainer profile without reviews has no rating', () async {
      final service = serviceAnswering({
        'name': 'Amar Test',
        'bio': null,
        'averageRating': null,
        'reviewCount': 0,
        'publishedPlanCount': 2,
      });

      final profile = await service.trainer(7);

      expect(requests.single.url.path, '/trainers/7');
      expect(profile.averageRating, isNull);
      expect(
        RatingFormat.text(profile.averageRating, profile.reviewCount),
        'Još nema ocjena',
      );
      expect(profile.publishedPlanCount, 2);
    });
  });
}
