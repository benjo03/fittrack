import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  // Built as local times, so the checks hold in every time zone of the device.
  final now = DateTime(2026, 12, 21, 15, 30);

  group('formatTime', () {
    test('shows hours and minutes of the local time with two digits', () {
      expect(formatTime(DateTime(2026, 12, 21, 7, 5).toUtc()), '07:05');
      expect(formatTime(DateTime(2026, 12, 21, 23, 59).toUtc()), '23:59');
      expect(formatTime(DateTime(2026, 12, 21, 0, 0).toUtc()), '00:00');
    });
  });

  group('formatDayLabel', () {
    test('today, yesterday and an older day', () {
      expect(
        formatDayLabel(DateTime(2026, 12, 21, 0, 1).toUtc(), now: now),
        'Danas',
      );
      expect(
        formatDayLabel(DateTime(2026, 12, 20, 23, 59).toUtc(), now: now),
        'Jučer',
      );
      expect(
        formatDayLabel(DateTime(2026, 12, 19, 12).toUtc(), now: now),
        '19.12.2026.',
      );
      expect(
        formatDayLabel(DateTime(2025, 1, 5, 12).toUtc(), now: now),
        '05.01.2025.',
      );
    });

    test('the day changes at local midnight, not at UTC midnight', () {
      final justBefore = DateTime(2026, 12, 20, 23, 59, 59).toUtc();
      final justAfter = DateTime(2026, 12, 21, 0, 0, 1).toUtc();

      expect(formatDayLabel(justBefore, now: now), 'Jučer');
      expect(formatDayLabel(justAfter, now: now), 'Danas');
    });

    test('a month and a year boundary still count yesterday', () {
      final newYear = DateTime(2027, 1, 1, 10);

      expect(
        formatDayLabel(DateTime(2026, 12, 31, 22).toUtc(), now: newYear),
        'Jučer',
      );
      expect(
        formatDayLabel(DateTime(2026, 12, 30, 22).toUtc(), now: newYear),
        '30.12.2026.',
      );
    });
  });

  group('formatListTime', () {
    test('the time today, Jučer yesterday, the date before that', () {
      expect(
        formatListTime(DateTime(2026, 12, 21, 9, 7).toUtc(), now: now),
        '09:07',
      );
      expect(
        formatListTime(DateTime(2026, 12, 20, 9, 7).toUtc(), now: now),
        'Jučer',
      );
      expect(
        formatListTime(DateTime(2026, 12, 1, 9, 7).toUtc(), now: now),
        '01.12.2026.',
      );
    });
  });

  group('isSameLocalDay', () {
    test('compares the local calendar day', () {
      expect(
        isSameLocalDay(
          DateTime(2026, 12, 21, 0, 1).toUtc(),
          DateTime(2026, 12, 21, 23, 59).toUtc(),
        ),
        isTrue,
      );
      expect(
        isSameLocalDay(
          DateTime(2026, 12, 20, 23, 59).toUtc(),
          DateTime(2026, 12, 21, 0, 1).toUtc(),
        ),
        isFalse,
      );
    });
  });

  group('MessagesRead', () {
    test('reads the push and treats the times as UTC', () {
      final read = MessagesRead.fromJson({
        'clientPlanId': 5,
        'readerRole': 'Trainer',
        'readAt': '2026-12-21T10:00:05',
        'upTo': '2026-12-21T10:00:00',
      });

      expect(read.readerRole, 'Trainer');
      expect(read.readAt.isUtc, isTrue);
      expect(read.upTo.isBefore(read.readAt), isTrue);
    });

    test('a push without the expected fields is rejected', () {
      expect(
        () => MessagesRead.fromJson({'clientPlanId': 5}),
        throwsA(isA<ApiException>()),
      );
    });
  });
}
