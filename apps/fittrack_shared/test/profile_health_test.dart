import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  late List<http.BaseRequest> requests;
  late Map<String, String> bodies;

  ApiClient clientAnswering(
    http.Response Function(http.BaseRequest request) answer,
  ) {
    requests = [];
    bodies = {};
    return ApiClient(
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
  }

  http.Response json(Object body, [int status = 200]) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), status);

  const userJson = {
    'username': 'client1',
    'email': 'client1@example.com',
    'firstName': 'Amar',
    'lastName': 'Test',
    'role': 'Client',
    'phoneNumber': null,
    'gender': 'Male',
    'dateOfBirth': '1995-05-20',
    'heightCm': 180,
    'bio': null,
    'profileImageUrl': '/users/me/image?v=abc',
    'trainerVerificationStatus': null,
  };

  group('User', () {
    test('reads gender, date of birth, height and the photo address', () {
      final user = User.fromJson(userJson);

      expect(user.gender, Genders.male);
      expect(user.dateOfBirth, DateTime(1995, 5, 20));
      expect(user.heightCm, 180);
      expect(user.profileImageUrl, '/users/me/image?v=abc');
    });

    test('a profile without the optional values reads as null', () {
      final user = User.fromJson({
        'username': 'u',
        'email': 'u@example.com',
        'firstName': 'A',
        'lastName': 'B',
        'role': 'Client',
      });

      expect(user.gender, isNull);
      expect(user.dateOfBirth, isNull);
      expect(user.heightCm, isNull);
      expect(user.profileImageUrl, isNull);
    });
  });

  group('ProfileService', () {
    test(
      'update sends the date as yyyy-MM-dd and empty values as null',
      () async {
        final service = ProfileService(clientAnswering((_) => json(userJson)));

        final user = await service.update(
          firstName: 'Amar',
          lastName: 'Test',
          email: 'client1@example.com',
          gender: Genders.male,
          dateOfBirth: DateTime(1995, 5, 2),
          heightCm: 180,
        );

        final body =
            jsonDecode(bodies['PUT /users/me']!) as Map<String, dynamic>;
        expect(body['dateOfBirth'], '1995-05-02');
        expect(body['phoneNumber'], isNull);
        expect(body['bio'], isNull);
        expect(body['heightCm'], 180);
        expect(user.fullName, 'Amar Test');
      },
    );

    test(
      'a photo with another extension is refused before it is sent',
      () async {
        final service = ProfileService(clientAnswering((_) => json(userJson)));

        await expectLater(
          service.uploadPhoto(fileName: 'virus.exe', bytes: const [1, 2]),
          throwsA(
            isA<ApiException>().having(
              (e) => e.message,
              'message',
              ImageFormats.unsupportedMessage,
            ),
          ),
        );
        expect(requests, isEmpty);
      },
    );

    test('a photo is posted as a multipart file field', () async {
      final service = ProfileService(clientAnswering((_) => json(userJson)));

      await service.uploadPhoto(fileName: 'a.JPG', bytes: const [1, 2, 3]);

      expect(requests.single.url.path, '/users/me/image');
      expect(requests.single.headers['content-type'], startsWith('multipart/'));
      expect(bodies['POST /users/me/image'], contains('name="file"'));
    });

    test('changing the password returns the new token of the answer', () async {
      final service = ProfileService(
        clientAnswering((_) => json({'token': 'renewed', 'user': userJson})),
      );

      final response = await service.changePassword(
        currentPassword: 'old1',
        newPassword: 'new12345',
        confirmPassword: 'new12345',
      );

      expect(response.token, 'renewed');
      expect(requests.single.url.path, '/users/me/password');
    });
  });

  group('HealthService', () {
    const entry = {
      'id': 3,
      'date': '2026-12-20',
      'weightKg': 80.5,
      'caloriesKcal': 2200,
    };

    test(
      'list sends paging and both days as dates and reads the page',
      () async {
        final service = HealthService(
          clientAnswering(
            (_) => json({
              'items': [entry],
              'page': 1,
              'pageSize': 10,
              'totalCount': 1,
              'totalPages': 1,
            }),
          ),
        );

        final page = await service.list(
          page: 1,
          pageSize: 10,
          from: DateTime(2026, 12, 1),
          to: DateTime(2026, 12, 21),
        );

        expect(requests.single.url.queryParameters, {
          'page': '1',
          'pageSize': '10',
          'from': '2026-12-01',
          'to': '2026-12-21',
        });
        expect(page.items.single.date, DateTime(2026, 12, 20));
        expect(page.items.single.weightKg, 80.5);
      },
    );

    test(
      'create and update send the date, the weight and the calories',
      () async {
        final service = HealthService(clientAnswering((_) => json(entry, 201)));

        await service.create(
          date: DateTime(2026, 12, 20),
          weightKg: 80.5,
          caloriesKcal: 2200,
        );
        await service.update(
          3,
          date: DateTime(2026, 12, 20),
          weightKg: 80,
          caloriesKcal: 2000,
        );

        expect(jsonDecode(bodies['POST /health-logs']!), {
          'date': '2026-12-20',
          'weightKg': 80.5,
          'caloriesKcal': 2200,
        });
        expect(requests.last.url.path, '/health-logs/3');
      },
    );

    test('no goal yet reads as null and a goal is set by its type', () async {
      var empty = true;
      final service = HealthService(
        clientAnswering(
          (request) => request.method == 'PUT' || !empty
              ? json({
                  'goalType': 'Lose',
                  'isCurrent': true,
                  'createdAt': '2026-12-21T10:00:00',
                })
              : http.Response('', 204),
        ),
      );

      expect(await service.currentGoal(), isNull);
      empty = false;
      final goal = await service.setGoal(GoalTypes.lose);

      expect(jsonDecode(bodies['PUT /goals/current']!), {
        'goalType': 'Lose',
        'targetWeightKg': null,
        'targetDate': null,
      });
      expect(goal.targetWeightKg, isNull);
      expect(goal.targetDate, isNull);
      expect(goal.goalType, GoalTypes.lose);
      expect(goal.createdAt.isUtc, isTrue);
    });

    test(
      'a goal with a target sends the weight and the day and reads them',
      () async {
        final service = HealthService(
          clientAnswering(
            (_) => json({
              'goalType': 'Lose',
              'isCurrent': true,
              'createdAt': '2026-12-21T10:00:00',
              'targetWeightKg': 72.5,
              'targetDate': '2027-03-01',
            }),
          ),
        );

        final goal = await service.setGoal(
          GoalTypes.lose,
          targetWeightKg: 72.5,
          targetDate: DateTime(2027, 3, 1),
        );

        expect(jsonDecode(bodies['PUT /goals/current']!), {
          'goalType': 'Lose',
          'targetWeightKg': 72.5,
          'targetDate': '2027-03-01',
        });
        expect(goal.targetWeightKg, 72.5);
        expect(goal.targetDate, DateTime(2027, 3, 1));
      },
    );
  });

  group('ProfileValidators', () {
    final today = DateTime(2026, 12, 21);

    test('height is optional and limited to 50 to 260 cm', () {
      expect(ProfileValidators.height(''), isNull);
      expect(ProfileValidators.height('50'), isNull);
      expect(ProfileValidators.height('260'), isNull);
      expect(ProfileValidators.height('49'), ProfileValidators.heightMessage);
      expect(ProfileValidators.height('261'), ProfileValidators.heightMessage);
      expect(
        ProfileValidators.height('180,5'),
        ProfileValidators.heightFormatMessage,
      );
    });

    test('the user is 13 to 120 years old on the day', () {
      expect(ProfileValidators.birthDate(null, today), isNull);
      // Exactly 13 today is accepted, one day short of 13 is not.
      expect(
        ProfileValidators.birthDate(DateTime(2013, 12, 21), today),
        isNull,
      );
      expect(
        ProfileValidators.birthDate(DateTime(2013, 12, 22), today),
        ProfileValidators.birthDateMessage,
      );
      // Exactly 120 today is accepted, one day over is not.
      expect(
        ProfileValidators.birthDate(DateTime(1906, 12, 21), today),
        isNull,
      );
      expect(
        ProfileValidators.birthDate(DateTime(1906, 12, 20), today),
        ProfileValidators.birthDateMessage,
      );
      expect(
        ProfileValidators.birthDate(today, today),
        ProfileValidators.birthDateMessage,
      );
      expect(
        ProfileValidators.birthDate(DateTime(2027, 1, 1), today),
        ProfileValidators.birthDateMessage,
      );
    });

    test('limits and messages equal the API', () {
      final rules = File('../../src/FitTrack.Api/Constants/ValidationRules.cs')
          .readAsStringSync();
      final messages = File(
        '../../src/FitTrack.Api/Constants/ValidationMessages.cs',
      ).readAsStringSync();
      int rule(String name) => int.parse(
        RegExp('public const int $name = (\\d+);').firstMatch(rules)![1]!,
      );
      String message(String name) =>
          RegExp('public const string $name = "(.+)";')
              .firstMatch(messages)![1]!;

      expect(ProfileValidators.minHeightCm, rule('MinHeightCm'));
      expect(ProfileValidators.maxHeightCm, rule('MaxHeightCm'));
      expect(ProfileValidators.minAgeYears, rule('MinAgeYears'));
      expect(ProfileValidators.maxAgeYears, rule('MaxAgeYears'));
      expect(ProfileValidators.heightMessage, message('Height'));
      expect(ProfileValidators.birthDateMessage, message('BirthDate'));
    });
  });

  group('HealthValidators', () {
    final today = DateTime(2026, 12, 21);

    test('weight accepts 20 to 500 with a comma or a point', () {
      expect(HealthValidators.weight('20'), isNull);
      expect(HealthValidators.weight('500'), isNull);
      expect(HealthValidators.weight('80,55'), isNull);
      expect(HealthValidators.weight('19.99'), HealthValidators.weightMessage);
      expect(HealthValidators.weight('500,01'), HealthValidators.weightMessage);
      expect(
        HealthValidators.weight('80,555'),
        HealthValidators.weightDecimalsMessage,
      );
      expect(
        HealthValidators.weight('1e2'),
        HealthValidators.weightFormatMessage,
      );
      expect(
        HealthValidators.weight(' '),
        HealthValidators.weightRequiredMessage,
      );
      expect(HealthValidators.parseWeight('80,5'), 80.5);
    });

    test('calories accept 500 to 10000', () {
      expect(HealthValidators.calories('500'), isNull);
      expect(HealthValidators.calories('10000'), isNull);
      expect(
        HealthValidators.calories('499'),
        HealthValidators.caloriesMessage,
      );
      expect(
        HealthValidators.calories('10001'),
        HealthValidators.caloriesMessage,
      );
      expect(
        HealthValidators.calories('22,5'),
        HealthValidators.caloriesMessage,
      );
      expect(
        HealthValidators.calories(''),
        HealthValidators.caloriesRequiredMessage,
      );
    });

    test('the date is required and not after today', () {
      expect(
        HealthValidators.date(null, today),
        HealthValidators.dateRequiredMessage,
      );
      expect(HealthValidators.date(today, today), isNull);
      expect(HealthValidators.date(DateTime(2026, 12, 20), today), isNull);
      expect(
        HealthValidators.date(DateTime(2026, 12, 22), today),
        HealthValidators.dateInFutureMessage,
      );
    });

    test('limits and messages equal the API', () {
      final limits = File('../../src/FitTrack.Api/Constants/HealthLogLimits.cs')
          .readAsStringSync();
      final messages = File(
        '../../src/FitTrack.Api/Constants/HealthLogMessages.cs',
      ).readAsStringSync();
      int limit(String name) => int.parse(
        RegExp('public const int $name = (\\d+);').firstMatch(limits)![1]!,
      );
      int text(String name) => int.parse(
        RegExp('public const string $name = "(\\d+)";').firstMatch(limits)![1]!,
      );
      String message(String name) =>
          RegExp('public const string $name = "(.+)";')
              .firstMatch(messages)![1]!;

      expect(HealthValidators.minWeightKg, text('MinWeightText'));
      expect(HealthValidators.maxWeightKg, text('MaxWeightText'));
      expect(HealthValidators.weightDecimals, limit('WeightDecimals'));
      expect(HealthValidators.minCaloriesKcal, limit('MinCaloriesKcal'));
      expect(HealthValidators.maxCaloriesKcal, limit('MaxCaloriesKcal'));
      expect(HealthValidators.weightMessage, message('Weight'));
      expect(HealthValidators.weightDecimalsMessage, message('WeightDecimals'));
      expect(HealthValidators.caloriesMessage, message('Calories'));
      expect(HealthValidators.dateRequiredMessage, message('DateRequired'));
      expect(HealthValidators.dateInFutureMessage, message('DateInFuture'));
    });
  });

  group('GoalValidators', () {
    final today = DateTime(2026, 12, 21);

    String? weight(
      String? value, {
      bool dateChosen = false,
      String goal = GoalTypes.lose,
      double? latest,
    }) => GoalValidators.targetWeight(
      value,
      dateChosen: dateChosen,
      goalType: goal,
      latestWeightKg: latest,
    );

    test('the weight is optional, 20 to 500 with two decimals', () {
      expect(weight(''), isNull);
      expect(
        weight('', dateChosen: true),
        GoalValidators.weightRequiredMessage,
      );
      expect(weight('abc'), GoalValidators.weightFormatMessage);
      expect(weight('19,99'), GoalValidators.weightMessage);
      expect(weight('500.01'), GoalValidators.weightMessage);
      expect(weight('70,123'), GoalValidators.weightDecimalsMessage);
      expect(weight('20'), isNull);
      expect(weight('500'), isNull);
      expect(weight('72,5'), isNull);
    });

    test('lose is below and gain above the latest logged weight', () {
      expect(
        weight('80', latest: 80),
        'Ciljna težina mora biti manja od posljednje unesene težine (80 kg).',
      );
      expect(weight('79,99', latest: 80), isNull);
      expect(
        weight('80', latest: 80.5, goal: GoalTypes.gain),
        'Ciljna težina mora biti veća od posljednje unesene težine (80,5 kg).',
      );
      expect(weight('80,51', latest: 80.5, goal: GoalTypes.gain), isNull);
      // Nothing to compare with while no weight is logged.
      expect(weight('30', goal: GoalTypes.gain), isNull);
    });

    test('the day is 7 days to 2 years ahead and comes with a weight', () {
      String? date(DateTime? value, {bool weightEntered = false}) =>
          GoalValidators.targetDate(value, today, weightEntered: weightEntered);

      expect(date(null), isNull);
      expect(
        date(null, weightEntered: true),
        GoalValidators.dateRequiredMessage,
      );
      expect(date(DateTime(2026, 12, 27)), GoalValidators.dateTooSoonMessage);
      expect(date(DateTime(2026, 12, 28)), isNull);
      expect(date(DateTime(2028, 12, 21)), isNull);
      expect(date(DateTime(2028, 12, 22)), GoalValidators.dateTooFarMessage);
    });

    test('limits and messages equal the API', () {
      final limits = File('../../src/FitTrack.Api/Constants/GoalLimits.cs')
          .readAsStringSync();
      final messages = File(
        '../../src/FitTrack.Api/Constants/HealthLogMessages.cs',
      ).readAsStringSync();
      int limit(String name) => int.parse(
        RegExp('public const int $name = (\\d+);').firstMatch(limits)![1]!,
      );
      String message(String name) =>
          RegExp('public const string $name = "(.+)";')
              .firstMatch(messages)![1]!;

      expect(GoalValidators.minDaysAhead, limit('MinDaysAhead'));
      expect(GoalValidators.maxYearsAhead, limit('MaxYearsAhead'));
      expect(GoalValidators.weightMessage, message('TargetWeight'));
      expect(
        GoalValidators.weightDecimalsMessage,
        message('TargetWeightDecimals'),
      );
      expect(
        GoalValidators.weightRequiredMessage,
        message('TargetWeightRequired'),
      );
      expect(GoalValidators.dateRequiredMessage, message('TargetDateRequired'));
      expect(GoalValidators.dateTooSoonMessage, message('TargetDateTooSoon'));
      expect(GoalValidators.dateTooFarMessage, message('TargetDateTooFar'));
      expect(GoalValidators.belowLatestTemplate, message('TargetBelowLatest'));
      expect(GoalValidators.aboveLatestTemplate, message('TargetAboveLatest'));
    });
  });
}
