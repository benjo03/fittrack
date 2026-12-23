import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('a client of a trainer is read, with and without a weight', () {
    final json = {
      'clientId': 7,
      'clientName': 'Emir Softić',
      'unreadMessageCount': 0,
      'latestWeightKg': null,
      'latestWeightDate': null,
      'weightChangeKg': null,
      'plans': [
        {
          'clientPlanId': 31,
          'planName': 'Plan snage',
          'startDate': '2026-12-18',
          'endDate': '2026-12-31',
          'day': 3,
          'totalDays': 14,
          'completedWorkoutCount': 1,
        },
      ],
    };

    final client = TrainerClient.fromJson(json);

    expect(client.latestWeightKg, isNull);
    expect(client.plans.single.endDate, DateTime(2026, 12, 31));
    expect(
      () => TrainerClient.fromJson({'clientId': 7}),
      throwsA(isA<ApiException>()),
    );
  });

  test('the content of a client plan sends only workouts, with their ids', () {
    final draft = PlanDraft.fromContentJson({
      'planName': 'Plan snage',
      'clientName': 'Emir Softić',
      'workouts': [
        {
          'id': 1,
          'name': 'Dan A',
          'exercises': [
            {
              'id': 2,
              'exerciseId': 3,
              'exerciseName': 'Potisak',
              'muscleGroupName': 'Grudi',
              'exerciseImageUrl': null,
              'sets': [
                {
                  'id': 4,
                  'setType': 'Normal',
                  'targetReps': 8,
                  'targetRepsMax': null,
                  'targetRir': null,
                  'isUnilateral': false,
                },
              ],
            },
          ],
        },
      ],
    });

    final body = draft.toJson();

    expect(PlanDraftValidator.validate(draft), isEmpty);
    expect(body.keys, ['workouts']);
    final workout = (body['workouts'] as List).single as Map;
    final exercise = (workout['exercises'] as List).single as Map;
    expect(workout['id'], 1);
    expect(exercise['id'], 2);
    expect(((exercise['sets'] as List).single as Map)['id'], 4);
  });
}
