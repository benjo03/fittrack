import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('hours are not padded, minutes and seconds are', () {
    expect(formatElapsed(Duration.zero), '0:00:00');
    expect(formatElapsed(const Duration(minutes: 5, seconds: 7)), '0:05:07');
    expect(
      formatElapsed(const Duration(hours: 26, minutes: 3, seconds: 59)),
      '26:03:59',
    );
  });

  test('a negative time is zero', () {
    expect(formatElapsed(const Duration(seconds: -90)), '0:00:00');
  });
}
