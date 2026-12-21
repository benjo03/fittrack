import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('WorkoutHistoryRange', () {
    test('starts at the beginning of the first day and ends at the beginning '
        'of the day after the last, both as UTC', () {
      final range = WorkoutHistoryRange.ofDays(
        DateTime(2026, 6, 15, 17, 30),
        DateTime(2026, 6, 16, 9),
      );

      expect(range.from, DateTime(2026, 6, 15).toUtc());
      expect(range.to, DateTime(2026, 6, 17).toUtc());
      expect(range.from!.isUtc, isTrue);
      expect(range.to!.isUtc, isTrue);
      expect(range.from!.toLocal().hour, 0);
      expect(range.to!.toLocal().hour, 0);
    });

    test('the last day of a month and of a year roll over correctly', () {
      final range = WorkoutHistoryRange.ofDays(null, DateTime(2026, 12, 31));

      expect(range.from, isNull);
      expect(range.to, DateTime(2027).toUtc());
    });

    test('a single day is a range of one calendar day', () {
      final day = DateTime(2026, 3, 29);
      final range = WorkoutHistoryRange.ofDays(day, day);

      expect(range.to!.isAfter(range.from!), isTrue);
      expect(range.to!.toLocal(), DateTime(2026, 3, 30));
    });

    test('"Do" before "Od" is refused with the message', () {
      expect(
        WorkoutHistoryRange.validate(
          DateTime(2026, 6, 20),
          DateTime(2026, 6, 19),
        ),
        WorkoutHistoryRange.invalidMessage,
      );
      expect(
        WorkoutHistoryRange.validate(
          DateTime(2026, 6, 20, 23),
          DateTime(2026, 6, 20, 1),
        ),
        isNull,
      );
      expect(WorkoutHistoryRange.validate(null, DateTime(2026, 6, 1)), isNull);
      expect(WorkoutHistoryRange.validate(DateTime(2026, 6, 1), null), isNull);
    });

    test('the message equals the API text', () {
      expect(
        WorkoutHistoryRange.invalidMessage,
        'Datum "Do" ne može biti prije datuma "Od".',
      );
    });
  });

  group('WorkoutFormat', () {
    test('volume is whole kilograms with a dot between thousands', () {
      expect(WorkoutFormat.volume(0), '0 kg');
      expect(WorkoutFormat.volume(950), '950 kg');
      expect(WorkoutFormat.volume(1150), '1.150 kg');
      expect(WorkoutFormat.volume(1234567.4), '1.234.567 kg');
    });

    test('duration is minutes, then hours and minutes', () {
      expect(WorkoutFormat.duration(const Duration(minutes: 45)), '45 min');
      expect(WorkoutFormat.duration(const Duration(minutes: 65)), '1 h 05 min');
      expect(WorkoutFormat.duration(Duration.zero), '0 min');
    });

    test('weight uses a comma for decimals', () {
      expect(WorkoutFormat.weight(60), '60');
      expect(WorkoutFormat.weight(62.5), '62,5');
    });
  });

  group('WorkoutHistoryItem', () {
    test('reads the API answer and never goes negative in duration', () {
      final item = WorkoutHistoryItem.fromJson({
        'id': 3,
        'name': 'Noge',
        'startedAt': '2026-12-20T17:00:00Z',
        'endedAt': '2026-12-20T18:05:00',
        'exerciseCount': 3,
        'completedSetCount': 9,
        'volumeKg': 1150,
      });

      expect(item.duration, const Duration(minutes: 65));
      expect(item.volumeKg, 1150.0);
      expect(item.endedAt.isUtc, isTrue);
    });

    test('a broken answer is a generic error', () {
      expect(
        () => WorkoutHistoryItem.fromJson({'id': 1}),
        throwsA(isA<ApiException>()),
      );
    });
  });
}
