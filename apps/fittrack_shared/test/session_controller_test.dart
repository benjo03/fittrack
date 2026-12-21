import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

const _storageFailure = TokenStorageException(FormatException('broken'));

class MemoryTokenStorage implements TokenStorage {
  MemoryTokenStorage([this.token]);

  String? token;

  @override
  Future<String?> read() async => token;

  @override
  Future<void> write(String value) async => token = value;

  @override
  Future<void> clear() async => token = null;
}

class BrokenTokenStorage extends MemoryTokenStorage {
  @override
  Future<String?> read() async => throw _storageFailure;

  @override
  Future<void> write(String value) async => throw _storageFailure;
}

class UndeletableTokenStorage extends MemoryTokenStorage {
  UndeletableTokenStorage([super.token]);

  @override
  Future<void> clear() async => throw _storageFailure;
}

Map<String, dynamic> userJson(String role) => {
  'username': 'u',
  'email': 'u@fittrack.test',
  'firstName': 'Ime',
  'lastName': 'Prezime',
  'role': role,
};

(SessionController, ApiClient) sessionWith(
  MemoryTokenStorage storage,
  Future<http.Response> Function(http.Request request) handler,
) {
  final client = ApiClient(
    baseUrl: 'http://api.test',
    httpClient: MockClient(handler),
  );
  final session = SessionController(
    client: client,
    authService: AuthService(client),
    storage: storage,
    allowedRoles: const {AppRoles.admin},
    roleRefusedMessage: 'refused',
  );
  return (session, client);
}

http.Response loginAs(String role) =>
    http.Response(jsonEncode({'token': 'new', 'user': userJson(role)}), 200);

void main() {
  test('an admin signs in and the token is stored', () async {
    final storage = MemoryTokenStorage();
    final (session, client) = sessionWith(
      storage,
      (_) async => loginAs(AppRoles.admin),
    );

    await session.login('u', 'p');

    expect(session.status, SessionStatus.signedIn);
    expect(storage.token, 'new');
    expect(client.token, 'new');
    expect(session.takeNotice(), 'Dobro došli, Ime.');
    expect(session.takeNotice(), isNull);
  });

  test('another role is refused, nothing is stored or logged out', () async {
    final storage = MemoryTokenStorage();
    final paths = <String>[];
    final (session, client) = sessionWith(storage, (request) async {
      paths.add(request.url.path);
      return loginAs(AppRoles.client);
    });

    await expectLater(
      session.login('u', 'p'),
      throwsA(isA<ApiException>().having((e) => e.message, 'm', 'refused')),
    );

    expect(storage.token, isNull);
    expect(client.token, isNull);
    expect(paths, ['/auth/login']);
  });

  test('spaces around the username are not sent', () async {
    String? sent;
    final (session, _) = sessionWith(MemoryTokenStorage(), (request) async {
      sent =
          (jsonDecode(request.body) as Map<String, dynamic>)['username']
              as String;
      return loginAs(AppRoles.admin);
    });

    await session.login('  u  ', ' p ');

    expect(sent, 'u');
  });

  test('a stored token restores the session', () async {
    final (session, _) = sessionWith(
      MemoryTokenStorage('saved'),
      (_) async => http.Response(jsonEncode(userJson(AppRoles.admin)), 200),
    );

    await session.restore();

    expect(session.status, SessionStatus.signedIn);
  });

  test('a rejected stored token is removed', () async {
    final storage = MemoryTokenStorage('saved');
    final (session, _) = sessionWith(
      storage,
      (_) async => http.Response('{}', 401),
    );

    await session.restore();
    await pumpEventQueue();

    expect(session.status, SessionStatus.signedOut);
    expect(session.takeNotice(), SessionController.expiredMessage);
    expect(storage.token, isNull);
  });

  test('an unreachable server keeps the stored token', () async {
    final storage = MemoryTokenStorage('saved');
    final (session, _) = sessionWith(
      storage,
      (_) async => throw http.ClientException('down'),
    );

    await session.restore();

    expect(session.status, SessionStatus.signedOut);
    expect(storage.token, 'saved');
  });

  test('a storage that cannot be read ends on the login screen', () async {
    final (session, _) = sessionWith(
      BrokenTokenStorage(),
      (_) async => loginAs(AppRoles.admin),
    );

    await session.restore();

    expect(session.status, SessionStatus.signedOut);
    expect(session.takeNotice(), SessionController.readFailedMessage);
  });

  test('a token that cannot be stored refuses the login', () async {
    final (session, client) = sessionWith(
      BrokenTokenStorage(),
      (_) async => loginAs(AppRoles.admin),
    );

    await expectLater(session.login('u', 'p'), throwsA(isA<ApiException>()));

    expect(client.token, isNull);
  });

  test('logout finishes when the stored token cannot be deleted', () async {
    final (session, client) = sessionWith(
      UndeletableTokenStorage(),
      (_) async => loginAs(AppRoles.admin),
    );
    await session.login('u', 'p');

    await session.logout();

    expect(session.status, SessionStatus.signedOut);
    expect(client.token, isNull);
    expect(session.takeNotice(), SessionController.clearFailedMessage);
  });

  test('an expired session ends when the token cannot be deleted', () async {
    final (session, _) = sessionWith(
      UndeletableTokenStorage('saved'),
      (_) async => http.Response('{}', 401),
    );

    await session.restore();
    await pumpEventQueue();

    expect(session.status, SessionStatus.signedOut);
    expect(session.takeNotice(), SessionController.expiredMessage);
  });

  test('a refused stored role ends when deleting fails', () async {
    final (session, client) = sessionWith(
      UndeletableTokenStorage('saved'),
      (_) async => http.Response(jsonEncode(userJson(AppRoles.client)), 200),
    );

    await session.restore();

    expect(session.status, SessionStatus.signedOut);
    expect(client.token, isNull);
    expect(session.takeNotice(), 'refused');
  });

  test('an unexpected user response ends on the login screen', () async {
    for (final body in ['{}', '{"username": 1}', '[]', 'not json']) {
      final storage = MemoryTokenStorage('saved');
      final (session, _) = sessionWith(
        storage,
        (_) async => http.Response(body, 200),
      );

      await session.restore();

      expect(session.status, SessionStatus.signedOut, reason: body);
      expect(session.takeNotice(), ApiException.genericMessage, reason: body);
      expect(storage.token, 'saved', reason: body);
    }
  });

  test('an unexpected login response is reported', () async {
    for (final body in ['{}', '{"token": "t", "user": {}}']) {
      final storage = MemoryTokenStorage();
      final (session, _) = sessionWith(
        storage,
        (_) async => http.Response(body, 200),
      );

      await expectLater(
        session.login('u', 'p'),
        throwsA(isA<ApiException>()),
        reason: body,
      );
      expect(storage.token, isNull, reason: body);
    }
  });

  test('logout clears the token even if the server is unreachable', () async {
    final storage = MemoryTokenStorage();
    final (session, client) = sessionWith(storage, (request) async {
      if (request.url.path == '/auth/logout') {
        throw http.ClientException('down');
      }
      return loginAs(AppRoles.admin);
    });
    await session.login('u', 'p');

    await session.logout();

    expect(session.status, SessionStatus.signedOut);
    expect(storage.token, isNull);
    expect(client.token, isNull);
    expect(session.takeNotice(), SessionController.logoutUnconfirmedMessage);
  });

  test('a registration signs in and stores the token', () async {
    final storage = MemoryTokenStorage();
    final (session, client) = sessionWith(
      storage,
      (_) async => loginAs(AppRoles.admin),
    );

    await session.register(
      () async => AuthResponse.fromJson({
        'token': 'created',
        'user': userJson(AppRoles.admin),
      }),
    );

    expect(session.status, SessionStatus.signedIn);
    expect(storage.token, 'created');
    expect(client.token, 'created');
    expect(session.takeNotice(), 'Nalog je kreiran. Dobro došli, Ime.');
  });

  test('refreshing replaces the signed in user', () async {
    var firstName = 'Ime';
    final (session, _) = sessionWith(
      MemoryTokenStorage('saved'),
      (_) async => http.Response(
        jsonEncode({...userJson(AppRoles.admin), 'firstName': firstName}),
        200,
      ),
    );
    await session.restore();

    firstName = 'Novo';
    await session.refreshUser();

    expect(session.user?.firstName, 'Novo');
  });

  test(
    'a renewed token after a password change replaces the old one',
    () async {
      final storage = MemoryTokenStorage();
      final (session, client) = sessionWith(
        storage,
        (_) async => loginAs(AppRoles.admin),
      );
      await session.login('u', 'p');

      await session.adoptRenewedToken(
        AuthResponse(
          token: 'renewed',
          user: User.fromJson({
            ...userJson(AppRoles.admin),
            'firstName': 'Novo',
          }),
        ),
      );

      expect(session.status, SessionStatus.signedIn);
      expect(storage.token, 'renewed');
      expect(client.token, 'renewed');
      expect(session.user?.firstName, 'Novo');
    },
  );

  test('a renewed token that cannot be stored signs the user out', () async {
    final (session, client) = sessionWith(
      BrokenTokenStorage(),
      (_) async => loginAs(AppRoles.admin),
    );

    await session.adoptRenewedToken(
      AuthResponse(
        token: 'renewed',
        user: User.fromJson(userJson(AppRoles.admin)),
      ),
    );

    expect(session.status, SessionStatus.signedOut);
    expect(client.token, isNull);
    expect(
      session.takeNotice(),
      SessionController.passwordChangedSignInMessage,
    );
  });

  test(
    'a saved profile replaces the signed in user without a request',
    () async {
      var requests = 0;
      final (session, _) = sessionWith(MemoryTokenStorage(), (_) async {
        requests++;
        return loginAs(AppRoles.admin);
      });
      await session.login('u', 'p');
      final before = requests;

      session.updateUser(
        User.fromJson({...userJson(AppRoles.admin), 'firstName': 'Novo'}),
      );

      expect(session.user?.firstName, 'Novo');
      expect(requests, before);
    },
  );
}
