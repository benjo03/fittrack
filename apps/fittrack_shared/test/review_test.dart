import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

Map<String, dynamic> details({Map<String, dynamic>? review}) => {
  'id': 7,
  'planName': 'Snaga 5x5',
  'trainerName': 'Amar Test',
  'clientName': 'Lejla Test',
  'status': 'Completed',
  'isPaid': true,
  'amount': 29.9,
  'refundedAmount': 0,
  'createdAt': '2026-12-01T08:00:00Z',
  'history': <Object>[],
  'workouts': <Object>[],
  'review': review,
};

void main() {
  test('details read the rating, and its absence', () {
    final rated = ClientPlanDetails.fromJson(
      details(
        review: {
          'rating': 4,
          'comment': 'Dobar plan.',
          'createdAt': '2026-12-20T08:00:00Z',
        },
      ),
    );

    expect(rated.review!.rating, 4);
    expect(rated.review!.comment, 'Dobar plan.');
    expect(ClientPlanDetails.fromJson(details()).review, isNull);
  });

  test('a rating is posted and the lists are told', () async {
    late http.Request sent;
    final service = ClientPlanService(
      ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          sent = request;
          return http.Response(jsonEncode(details()), 201);
        }),
      ),
    );

    await service.review(7, 5, null);

    expect(sent.url.path, '/client-plans/7/review');
    expect(jsonDecode(sent.body), {'rating': 5});
    expect(service.changed.value, 1);
  });

  test('stars are required and the comment has a limit', () {
    expect(Validators.rating(null), 'Ocjena je obavezna.');
    expect(Validators.rating(0), 'Ocjena mora biti od 1 do 5.');
    expect(Validators.rating(6), 'Ocjena mora biti od 1 do 5.');
    expect(Validators.rating(1), isNull);
    expect(Validators.reviewComment(''), isNull);
    expect(Validators.reviewComment('a' * 1000), isNull);
    expect(
      Validators.reviewComment('a' * 1001),
      'Komentar može imati najviše 1000 znakova.',
    );
  });

  test('a row of the trainer list keeps its rating', () {
    final plan = PlanListItem.fromJson({
      'id': 1,
      'name': 'Snaga',
      'splitTypeName': 'Full body',
      'durationWeeks': 2,
      'price': 20,
      'isPublished': false,
      'workoutCount': 1,
      'activeClientCount': 0,
      'averageRating': 4.5,
      'reviewCount': 2,
    }).withPublished(true);

    expect(plan.averageRating, 4.5);
    expect(plan.reviewCount, 2);
  });
}
