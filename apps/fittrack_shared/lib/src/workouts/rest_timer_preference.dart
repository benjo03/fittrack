import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// The rest timer preference could not be read or written.
class RestTimerPreferenceException implements Exception {
  const RestTimerPreferenceException(this.cause);

  final Exception cause;
}

typedef RestTimerSettings = ({bool isEnabled, int seconds});

/// The choices for the rest timer, kept on the device only. Implementations
/// throw [RestTimerPreferenceException] when the storage fails.
abstract interface class RestTimerPreference {
  static const choices = [60, 90, 120, 180];
  static const defaultSeconds = 90;

  Future<RestTimerSettings> read();

  Future<void> writeEnabled(bool isEnabled);

  Future<void> writeSeconds(int seconds);
}

/// Keeps the choices in the protected storage, under keys that logout does not
/// delete.
class SecureRestTimerPreference implements RestTimerPreference {
  const SecureRestTimerPreference([
    this._storage = const FlutterSecureStorage(),
  ]);

  static const _enabledKey = 'fittrack_rest_timer_enabled';
  static const _secondsKey = 'fittrack_rest_timer_seconds';

  final FlutterSecureStorage _storage;

  @override
  Future<RestTimerSettings> read() => _guard(() async {
    final enabled = await _storage.read(key: _enabledKey);
    final stored = int.tryParse(await _storage.read(key: _secondsKey) ?? '');
    return (
      isEnabled: enabled == 'true',
      seconds: RestTimerPreference.choices.contains(stored)
          ? stored!
          : RestTimerPreference.defaultSeconds,
    );
  });

  @override
  Future<void> writeEnabled(bool isEnabled) =>
      _guard(() => _storage.write(key: _enabledKey, value: '$isEnabled'));

  @override
  Future<void> writeSeconds(int seconds) =>
      _guard(() => _storage.write(key: _secondsKey, value: '$seconds'));

  // Each platform fails with its own exception type.
  Future<T> _guard<T>(Future<T> Function() action) async {
    try {
      return await action();
    } on Exception catch (error) {
      throw RestTimerPreferenceException(error);
    }
  }
}
