import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// The rest timer of an active workout. It is local: it runs only while the
/// workout page is open and sends no notification. While it is switched on it
/// starts after a set is completed and buzzes once when it reaches zero.
class RestTimerController extends ChangeNotifier {
  bool _isEnabled = false;
  int _seconds = RestTimerPreference.defaultSeconds;
  DateTime? _endsAt;
  Timer? _ticker;

  /// The length of the next rest, in seconds.
  int get seconds => _seconds;
  bool get isEnabled => _isEnabled;
  bool get isRunning => _endsAt != null;

  int get remainingSeconds {
    final end = _endsAt;
    if (end == null) {
      return 0;
    }
    final remaining = end.difference(DateTime.now().toUtc());
    return remaining.isNegative ? 0 : (remaining.inMilliseconds / 1000).ceil();
  }

  set seconds(int value) {
    _seconds = value;
    notifyListeners();
  }

  /// Switching the timer off also stops a running rest, without a buzz.
  set isEnabled(bool value) {
    _isEnabled = value;
    if (!value) {
      _stop();
    }
    notifyListeners();
  }

  void start() {
    if (!_isEnabled) {
      return;
    }
    _ticker?.cancel();
    _endsAt = DateTime.now().toUtc().add(Duration(seconds: _seconds));
    _ticker = Timer.periodic(const Duration(milliseconds: 250), (_) => _tick());
    notifyListeners();
  }

  void skip() {
    _stop();
    notifyListeners();
  }

  void _tick() {
    if (remainingSeconds > 0) {
      notifyListeners();
      return;
    }
    _stop();
    unawaited(HapticFeedback.vibrate());
    notifyListeners();
  }

  void _stop() {
    _ticker?.cancel();
    _ticker = null;
    _endsAt = null;
  }

  @override
  void dispose() {
    _ticker?.cancel();
    super.dispose();
  }
}

/// The switch of the rest timer and, while it is on, the countdown of the rest
/// or the choice of its length.
class RestTimerBar extends StatelessWidget {
  const RestTimerBar({
    super.key,
    required this.controller,
    required this.isLoading,
    required this.onEnabledChanged,
    required this.onSecondsChanged,
  });

  final RestTimerController controller;

  /// True until the stored choice is read; the switch is disabled meanwhile.
  final bool isLoading;
  final ValueChanged<bool> onEnabledChanged;
  final ValueChanged<int> onSecondsChanged;

  static String format(int seconds) =>
      '${seconds ~/ 60}:${(seconds % 60).toString().padLeft(2, '0')}';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;

    return ListenableBuilder(
      listenable: controller,
      builder: (context, _) {
        final isRunning = controller.isRunning;
        return Material(
          color: isRunning
              ? scheme.primaryContainer
              : scheme.surfaceContainerHigh,
          child: SafeArea(
            top: false,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
              child: Row(
                children: [
                  Icon(Icons.timer_outlined, color: scheme.onSurfaceVariant),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      !controller.isEnabled
                          ? 'Tajmer odmora isključen'
                          : isRunning
                          ? 'Odmor: ${format(controller.remainingSeconds)}'
                          : 'Odmor nakon serije',
                      style: theme.textTheme.titleMedium,
                    ),
                  ),
                  if (isRunning)
                    TextButton(
                      onPressed: controller.skip,
                      child: const Text('Preskoči'),
                    )
                  else if (controller.isEnabled)
                    DropdownButton<int>(
                      value: controller.seconds,
                      underline: const SizedBox.shrink(),
                      onChanged: (value) {
                        if (value != null) {
                          onSecondsChanged(value);
                        }
                      },
                      items: [
                        for (final value in RestTimerPreference.choices)
                          DropdownMenuItem(
                            value: value,
                            child: Text('$value s'),
                          ),
                      ],
                    ),
                  const SizedBox(width: 8),
                  Tooltip(
                    message: isLoading
                        ? 'Postavka se učitava.'
                        : 'Tajmer odmora',
                    child: Switch(
                      value: controller.isEnabled,
                      onChanged: isLoading ? null : onEnabledChanged,
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      },
    );
  }
}
