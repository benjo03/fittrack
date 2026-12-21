import 'dart:io';

import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.BaseRequest> requests;
  late Map<String, String> bodies;

  WorkoutService serviceAnswering(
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
    return WorkoutService(client);
  }

  http.Response json(Object body, [int status = 200]) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), status);

  const workoutJson = {
    'id': 5,
    'name': 'Noge',
    'status': 'InProgress',
    'startedAt': '2026-12-21T10:00:00',
    'endedAt': null,
    'clientPlanId': null,
    'planWorkoutId': null,
    'exercises': [
      {
        'id': 11,
        'exerciseId': 3,
        'exerciseName': 'Čučanj',
        'muscleGroupName': 'Noge',
        'imageUrl': null,
        'order': 0,
        'sets': [
          {
            'id': 21,
            'order': 0,
            'setType': 'Normal',
            'weightKg': 60,
            'reps': 8,
            'rir': null,
            'completedAt': '2026-12-21T10:05:00Z',
          },
          {
            'id': 22,
            'order': 1,
            'setType': 'WarmUp',
            'weightKg': 40.5,
            'reps': null,
            'rir': 2,
            'completedAt': null,
          },
        ],
        'targets': [
          {
            'order': 0,
            'setType': 'Normal',
            'targetReps': 8,
            'targetRepsMax': 12,
            'targetRir': 2,
            'isUnilateral': false,
          },
        ],
      },
    ],
  };

  test('a workout is read with sets, targets and UTC times', () async {
    final service = serviceAnswering((_) => json(workoutJson));

    final workout = (await service.active())!;

    expect(workout.name, 'Noge');
    expect(workout.startedAt, DateTime.utc(2026, 12, 21, 10));
    expect(workout.completedSetCount, 1);
    final exercise = workout.exercises.single;
    expect(exercise.sets[0].isCompleted, isTrue);
    expect(exercise.sets[1].isWarmUp, isTrue);
    expect(exercise.sets[1].weightKg, 40.5);
    expect(exercise.targetFor(0)!.targetRepsMax, 12);
    expect(exercise.targetFor(1), isNull);
  });

  test('no active workout (204 without a body) gives null', () async {
    final service = serviceAnswering((_) => http.Response('', 204));

    expect(await service.active(), isNull);
    expect(requests.single.url.path, '/workouts/active');
  });

  test('start sends the plan workout and only the given fields', () async {
    final service = serviceAnswering((_) => json(workoutJson, 201));

    await service.start(planWorkoutId: 9);
    await service.start();

    expect(
      jsonDecode(bodies['POST /workouts']!),
      isA<Map<String, dynamic>>().having((body) => body.keys, 'keys', isEmpty),
    );
    expect(requests.first.method, 'POST');
  });

  test('set calls use the documented routes and bodies', () async {
    final service = serviceAnswering((_) => json(workoutJson));

    await service.addSet(
      5,
      11,
      setType: 'Normal',
      weightKg: 62.5,
      reps: 8,
      rir: null,
    );
    await service.updateSet(
      5,
      11,
      21,
      setType: 'WarmUp',
      weightKg: 0,
      reps: 5,
      rir: 1,
    );
    await service.completeSet(5, 11, 21);
    await service.removeSet(5, 11, 21);

    expect(requests.map((r) => '${r.method} ${r.url.path}'), [
      'POST /workouts/5/exercises/11/sets',
      'PUT /workouts/5/exercises/11/sets/21',
      'POST /workouts/5/exercises/11/sets/21/complete',
      'DELETE /workouts/5/exercises/11/sets/21',
    ]);
    expect(jsonDecode(bodies['POST /workouts/5/exercises/11/sets']!), {
      'setType': 'Normal',
      'weightKg': 62.5,
      'reps': 8,
      'rir': null,
    });
  });

  test('exercise, reorder, finish and discard calls', () async {
    final service = serviceAnswering((_) => json(workoutJson));

    await service.addExercise(5, 3);
    await service.removeExercise(5, 11);
    await service.reorder(5, [12, 11]);
    await service.finish(5);
    await service.finish(5, updateRoutine: true);
    await service.swapExercise(5, 11, 8);
    await service.discard(5);

    expect(requests.map((r) => '${r.method} ${r.url.path}'), [
      'POST /workouts/5/exercises',
      'DELETE /workouts/5/exercises/11',
      'PUT /workouts/5/exercises/order',
      'POST /workouts/5/finish',
      'POST /workouts/5/finish',
      'PUT /workouts/5/exercises/11/swap',
      'POST /workouts/5/discard',
    ]);
    expect(jsonDecode(bodies['PUT /workouts/5/exercises/order']!), {
      'exerciseIds': [12, 11],
    });
    expect(jsonDecode(bodies['PUT /workouts/5/exercises/11/swap']!), {
      'exerciseId': 8,
    });
    expect(jsonDecode(bodies['POST /workouts/5/finish']!), {
      'updateRoutine': true,
    });
  });

  test('a server error keeps its message and field errors', () async {
    final service = serviceAnswering(
      (_) => json({
        'detail':
            'Trening bez završene serije ne možete završiti, odbacite ga.',
        'errors': {
          'reps': ['Broj ponavljanja mora biti između 1 i 100.'],
        },
      }, 400),
    );

    await expectLater(
      service.completeSet(5, 11, 21),
      throwsA(
        isA<ApiException>()
            .having((e) => e.statusCode, 'status', 400)
            .having((e) => e.fieldErrors['reps'], 'reps', isNotNull),
      ),
    );
  });

  test('createCustom posts to the custom route', () async {
    requests = [];
    bodies = {};
    final client = ApiClient(
      baseUrl: 'http://api.test',
      httpClient: MockClient.streaming((request, bodyStream) async {
        requests.add(request);
        bodies[request.url.path] = utf8.decode(await bodyStream.toBytes());
        return http.StreamedResponse(
          Stream.value(
            utf8.encode(
              jsonEncode({
                'id': 99,
                'name': 'Moja vježba',
                'muscleGroupId': 1,
                'muscleGroupName': 'Noge',
                'equipmentTypeId': 2,
                'equipmentTypeName': 'Šipka',
                'description': null,
                'imageUrl': null,
                'isCustom': true,
                'canEdit': true,
                'planUsageCount': 0,
              }),
            ),
          ),
          201,
        );
      }),
    )..token = 'secret';

    final created = await ExerciseService(
      client,
    ).createCustom(name: 'Moja vježba', muscleGroupId: 1, equipmentTypeId: 2);

    expect(created.isCustom, isTrue);
    expect(requests.single.url.path, '/exercises/custom');
    expect(jsonDecode(bodies['/exercises/custom']!)['name'], 'Moja vježba');
  });

  group('validators', () {
    test('weight allows 0 and 1000, accepts a comma, refuses the rest', () {
      expect(WorkoutValidators.weight('0'), isNull);
      expect(WorkoutValidators.weight('1000'), isNull);
      expect(WorkoutValidators.weight('62,5'), isNull);
      expect(WorkoutValidators.weight(''), isNull);
      expect(
        WorkoutValidators.weight('1000.5'),
        WorkoutValidators.weightMessage,
      );
      expect(WorkoutValidators.weight('-1'), WorkoutValidators.weightMessage);
      expect(WorkoutValidators.weight('abc'), WorkoutValidators.weightMessage);
    });

    test('reps need 1 to 100, RIR 0 to 10 and may be left out', () {
      expect(WorkoutValidators.reps(null), WorkoutValidators.repsMessage);
      expect(WorkoutValidators.reps(0), WorkoutValidators.repsMessage);
      expect(WorkoutValidators.reps(101), WorkoutValidators.repsMessage);
      expect(WorkoutValidators.reps(1), isNull);
      expect(WorkoutValidators.reps(100), isNull);
      expect(WorkoutValidators.rir(null), isNull);
      expect(WorkoutValidators.rir(11), WorkoutValidators.rirMessage);
      expect(WorkoutValidators.rir(10), isNull);
    });

    test('limits equal the C# source', () {
      final limits = File('../../src/FitTrack.Api/Constants/WorkoutLimits.cs')
          .readAsStringSync();
      final messages = File(
        '../../src/FitTrack.Api/Constants/WorkoutMessages.cs',
      ).readAsStringSync();

      expect(
        limits,
        contains('MaxExercises = ${WorkoutValidators.maxExercises};'),
      );
      expect(
        limits,
        contains(
          'MaxSetsPerExercise = ${WorkoutValidators.maxSetsPerExercise};',
        ),
      );
      expect(limits, contains('MaxWeightText = "1000"'));
      for (final text in [
        WorkoutValidators.weightMessage,
        WorkoutValidators.repsMessage,
        WorkoutValidators.rirMessage,
      ]) {
        expect(messages, contains(text));
      }
    });
  });

  test('details carry the workouts of the copy, none when absent', () {
    final base = {
      'id': 1,
      'planName': 'Plan',
      'trainerName': 'T',
      'clientName': 'C',
      'status': 'Confirmed',
      'isPaid': true,
      'amount': 10,
      'currency': 'BAM',
      'refundedAmount': 0,
      'startDate': '2026-12-21',
      'endDate': '2027-01-21',
      'createdAt': '2026-12-20T10:00:00Z',
      'cancellationReason': null,
      'history': <Object>[],
    };

    final withWorkouts = ClientPlanDetails.fromJson({
      ...base,
      'workouts': [
        {'id': 4, 'name': 'Dan A', 'exerciseCount': 5},
      ],
    });
    final without = ClientPlanDetails.fromJson(base);

    expect(withWorkouts.workouts.single.name, 'Dan A');
    expect(withWorkouts.workouts.single.exerciseCount, 5);
    expect(without.workouts, isEmpty);
  });
}
