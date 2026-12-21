import 'package:fittrack_mobile/widgets/rest_timer_bar.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  test('the timer counts down, buzzes once at zero and stops', () async {
    final buzzes = <String>[];
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger
        .setMockMethodCallHandler(SystemChannels.platform, (call) async {
          if (call.method == 'HapticFeedback.vibrate') {
            buzzes.add(call.method);
          }
          return null;
        });
    addTearDown(
      () => TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger
          .setMockMethodCallHandler(SystemChannels.platform, null),
    );
    final controller = RestTimerController()..seconds = 1;
    addTearDown(controller.dispose);

    expect(controller.isRunning, isFalse);
    controller.start();
    expect(controller.isRunning, isTrue);
    expect(controller.remainingSeconds, 1);

    await Future<void>.delayed(const Duration(milliseconds: 1500));

    expect(controller.isRunning, isFalse);
    expect(buzzes, hasLength(1));
  });

  test('the default is 90 seconds with four choices', () {
    final controller = RestTimerController();
    addTearDown(controller.dispose);

    expect(controller.seconds, 90);
    expect(RestTimerController.choices, [60, 90, 120, 180]);
  });

  test('skip stops the rest without a buzz', () {
    final controller = RestTimerController()..start();
    addTearDown(controller.dispose);

    controller.skip();

    expect(controller.isRunning, isFalse);
    expect(controller.remainingSeconds, 0);
  });

  test('time format is m:ss', () {
    expect(RestTimerBar.format(90), '1:30');
    expect(RestTimerBar.format(5), '0:05');
  });
}
