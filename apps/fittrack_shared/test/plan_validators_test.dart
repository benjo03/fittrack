import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

String serverFile(String name) =>
    File('../../src/FitTrack.Api/$name').readAsStringSync();

/// `public const <type> Name = value;` lines of a C# constants class.
Map<String, String> constants(String source) => {
  for (final match in RegExp(
    r'public const \w+ (\w+) = (.+);',
  ).allMatches(source))
    match.group(1)!: match.group(2)!,
};

String text(String literal) => literal.replaceAll('"', '');

void main() {
  final limits = constants(serverFile('Constants/PlanLimits.cs'));
  final fields = constants(serverFile('Constants/FieldLengths.cs'));
  final messages = constants(serverFile('Constants/PlanMessages.cs'));

  group('limits and messages equal the API', () {
    test('limits', () {
      expect(
        PlanLimits.maxPersonalPlans,
        int.parse(limits['MaxPersonalPlans']!),
      );
      expect(PlanLimits.nameMinLength, int.parse(limits['NameMinLength']!));
      expect(PlanLimits.nameMaxLength, int.parse(fields['Name']!));
      expect(
        PlanLimits.descriptionMaxLength,
        int.parse(fields['Description']!),
      );
      expect(PlanLimits.minWeeks, int.parse(limits['MinWeeks']!));
      expect(PlanLimits.maxWeeks, int.parse(limits['MaxWeeks']!));
      expect(PlanLimits.minPrice, double.parse(text(limits['MinPriceText']!)));
      expect(PlanLimits.maxPrice, double.parse(text(limits['MaxPriceText']!)));
      expect(PlanLimits.maxWorkouts, int.parse(limits['MaxWorkouts']!));
      expect(
        PlanLimits.maxExercisesPerWorkout,
        int.parse(limits['MaxExercisesPerWorkout']!),
      );
      expect(
        PlanLimits.maxSetsPerExercise,
        int.parse(limits['MaxSetsPerExercise']!),
      );
      expect(PlanLimits.minReps, int.parse(limits['MinReps']!));
      expect(PlanLimits.maxReps, int.parse(limits['MaxReps']!));
      expect(PlanLimits.minRir, int.parse(limits['MinRir']!));
      expect(PlanLimits.maxRir, int.parse(limits['MaxRir']!));
    });

    test('messages', () {
      final expected = {
        'NameLength': PlanValidators.nameMessage,
        'DescriptionLength': PlanValidators.descriptionMessage,
        'SplitTypeRequired': PlanValidators.splitTypeMessage,
        'Weeks': PlanValidators.weeksMessage,
        'Price': PlanValidators.priceMessage,
        'WorkoutsRequired': PlanValidators.workoutsMessage,
        'WorkoutName': PlanValidators.workoutNameMessage,
        'ExercisesRequired': PlanValidators.exercisesMessage,
        'ExerciseRequired': PlanValidators.exerciseMessage,
        'SetsRequired': PlanValidators.setsMessage,
        'Reps': PlanValidators.repsMessage,
        'Rir': PlanValidators.rirMessage,
        'RepsMax': PlanValidators.repsMaxMessage,
        'RepsRange': PlanValidators.repsRangeMessage,
      };
      expected.forEach((name, message) {
        expect(text(messages[name]!), message, reason: name);
      });
    });

    test('set types', () {
      final source = serverFile('Entities/Enums/SetType.cs');
      final members = RegExp(
        r'^\s+(\w+),?\s*$',
        multiLine: true,
      ).allMatches(source.substring(source.indexOf('{'))).map((m) => m[1]);
      expect(SetTypes.all, members.toList());
    });
  });

  group('plan validators', () {
    test('name counts trimmed characters', () {
      expect(PlanValidators.name(' a '), PlanValidators.nameMessage);
      expect(PlanValidators.name('ab'), isNull);
      expect(PlanValidators.name('a' * 101), PlanValidators.nameMessage);
    });

    test('description may be empty and has a maximum', () {
      expect(PlanValidators.description(''), isNull);
      expect(PlanValidators.description('a' * 2001), isNotNull);
    });

    test('weeks are whole numbers from 1 to 52', () {
      expect(PlanValidators.weeks('0'), PlanValidators.weeksMessage);
      expect(PlanValidators.weeks('1'), isNull);
      expect(PlanValidators.weeks('52'), isNull);
      expect(PlanValidators.weeks('53'), PlanValidators.weeksMessage);
      expect(PlanValidators.weeks('2,5'), PlanValidators.weeksMessage);
      expect(PlanValidators.weeks(''), PlanValidators.weeksMessage);
    });

    test('price accepts comma and dot with at most two decimals', () {
      expect(PlanValidators.price('9,99'), isNull);
      expect(PlanValidators.price('9.99'), isNull);
      expect(PlanValidators.price('2'), isNull);
      expect(PlanValidators.price('9999,99'), isNull);
      expect(PlanValidators.price('1,99'), PlanValidators.priceMessage);
      expect(PlanValidators.price('10000'), PlanValidators.priceMessage);
      expect(
        PlanValidators.price('9,999'),
        PlanValidators.priceDecimalsMessage,
      );
      expect(PlanValidators.price('abc'), PlanValidators.priceMessage);
      expect(PlanValidators.price(''), PlanValidators.priceMessage);
      expect(PlanValidators.parsePrice('9,99'), 9.99);
      expect(PlanValidators.formatPrice(9.5), '9,50');
    });

    test('reps are required and RIR is optional', () {
      expect(PlanValidators.reps(''), PlanValidators.repsMessage);
      expect(PlanValidators.reps('101'), PlanValidators.repsMessage);
      expect(PlanValidators.reps('100'), isNull);
      expect(PlanValidators.rir(''), isNull);
      expect(PlanValidators.rir('0'), isNull);
      expect(PlanValidators.rir('11'), PlanValidators.rirMessage);
    });
  });

  group('plan json', () {
    test('a draft is sent as a number price and ids only when known', () {
      final draft = PlanDraft(
        name: ' Plan ',
        splitTypeId: 1,
        durationWeeks: 4,
        price: 9.99,
        workouts: [
          PlanWorkoutDraft(
            name: 'A',
            exercises: [
              PlanExerciseDraft(
                exerciseId: 5,
                exerciseName: 'Čučanj',
                muscleGroupName: 'Noge',
                imageUrl: null,
              ),
            ],
          ),
        ],
      );
      final json = draft.toJson();
      expect(json['name'], 'Plan');
      expect(json['price'], 9.99);
      expect(json['description'], isNull);
      final workout = (json['workouts'] as List).single as Map;
      expect(workout.containsKey('id'), isFalse);
      final set =
          ((workout['exercises'] as List).single as Map)['sets'] as List;
      expect((set.single as Map)['targetReps'], PlanExerciseDraft.defaultReps);
      expect((set.single as Map)['setType'], SetTypes.normal);
    });
  });
}
