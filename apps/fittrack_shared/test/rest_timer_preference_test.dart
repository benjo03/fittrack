import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

/// Fails every call, the way a platform plugin does.
class _FailingSecureStorage implements FlutterSecureStorage {
  @override
  dynamic noSuchMethod(Invocation invocation) =>
      Future<Never>.error(const FormatException('corrupt'));
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() => FlutterSecureStorage.setMockInitialValues({}));

  test('the timer is off with 90 seconds when nothing is stored', () async {
    final settings = await const SecureRestTimerPreference().read();

    expect(settings, (isEnabled: false, seconds: 90));
  });

  test('the switch and the duration survive a restart', () async {
    const before = SecureRestTimerPreference();
    await before.writeEnabled(true);
    await before.writeSeconds(180);

    final settings = await const SecureRestTimerPreference().read();

    expect(settings, (isEnabled: true, seconds: 180));
  });

  for (final stored in ['75', '0', '-60', 'abc', '']) {
    test('the stored duration "$stored" falls back to 90', () async {
      FlutterSecureStorage.setMockInitialValues({
        'fittrack_rest_timer_seconds': stored,
      });

      final settings = await const SecureRestTimerPreference().read();

      expect(settings.seconds, 90);
    });
  }

  test('a storage failure becomes RestTimerPreferenceException', () async {
    final preference = SecureRestTimerPreference(_FailingSecureStorage());
    final matcher = throwsA(isA<RestTimerPreferenceException>());

    await expectLater(preference.read(), matcher);
    await expectLater(preference.writeEnabled(true), matcher);
    await expectLater(preference.writeSeconds(60), matcher);
  });

  test('logging out removes the token and keeps the preference', () async {
    const preference = SecureRestTimerPreference();
    await preference.writeEnabled(true);
    await preference.writeSeconds(120);
    final client = ApiClient(
      baseUrl: 'http://api.test',
      httpClient: MockClient(
        (request) async => http.Response(
          jsonEncode({
            'token': 'new',
            'user': {
              'username': 'u',
              'email': 'u@fittrack.test',
              'firstName': 'Ime',
              'lastName': 'Prezime',
              'role': AppRoles.client,
            },
          }),
          200,
        ),
      ),
    );
    final session = SessionController(
      client: client,
      authService: AuthService(client),
      storage: const SecureTokenStorage(),
      allowedRoles: const {AppRoles.client},
      roleRefusedMessage: 'refused',
    );
    await session.login('u', 'test');
    expect(await const SecureTokenStorage().read(), 'new');

    await session.logout();

    expect(await const SecureTokenStorage().read(), isNull);
    expect(await preference.read(), (isEnabled: true, seconds: 120));
  });
}
