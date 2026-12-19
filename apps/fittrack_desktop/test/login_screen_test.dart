import 'package:fittrack_desktop/app.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

class FakeAuthService implements AuthService {
  FakeAuthService(this.role);

  final String role;
  ApiException? failure;

  User get _user => User(
    username: 'u',
    email: 'u@fittrack.test',
    firstName: 'Ime',
    lastName: 'Prezime',
    role: role,
  );

  @override
  Future<AuthResponse> login(String username, String password) async {
    final error = failure;
    if (error != null) {
      throw error;
    }
    return AuthResponse(token: 'token', user: _user);
  }

  @override
  Future<User> currentUser() async => _user;

  @override
  Future<void> logout() async {}
}

class EmptyTokenStorage implements TokenStorage {
  @override
  Future<String?> read() async => null;

  @override
  Future<void> write(String token) async {}

  @override
  Future<void> clear() async {}
}

Future<void> pumpApp(WidgetTester tester, FakeAuthService auth) async {
  final client = ApiClient(baseUrl: 'http://api.test');
  final session = SessionController(
    client: client,
    authService: auth,
    storage: EmptyTokenStorage(),
    allowedRoles: const {AppRoles.admin},
    roleRefusedMessage: adminOnlyMessage,
  );
  await tester.pumpWidget(FitTrackDesktopApp(session: session, client: client));
  await session.restore();
  await tester.pumpAndSettle();
}

Future<void> signIn(WidgetTester tester) async {
  await tester.enterText(find.byType(TextFormField).first, 'u');
  await tester.enterText(find.byType(TextFormField).last, 'p');
  await tester.tap(find.text('Prijavi se'));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('empty fields show the message under each field', (tester) async {
    await pumpApp(tester, FakeAuthService(AppRoles.admin));

    await tester.tap(find.text('Prijavi se'));
    await tester.pumpAndSettle();

    expect(find.text(Validators.requiredMessage), findsNWidgets(2));
  });

  testWidgets('the application shows built-in texts in Bosnian', (
    tester,
  ) async {
    await pumpApp(tester, FakeAuthService(AppRoles.admin));

    final field = tester.element(find.byType(TextFormField).first);

    expect(Localizations.localeOf(field), AppLocalization.locale);
    expect(MaterialLocalizations.of(field).copyButtonLabel, 'Kopiraj');
  });

  testWidgets('the server message is shown', (tester) async {
    final auth = FakeAuthService(AppRoles.admin)
      ..failure = const ApiException('Pogrešno korisničko ime ili lozinka.');
    await pumpApp(tester, auth);

    await signIn(tester);

    expect(find.text('Pogrešno korisničko ime ili lozinka.'), findsOneWidget);
  });

  testWidgets('one click sends again after a server field error', (
    tester,
  ) async {
    final auth = FakeAuthService(AppRoles.admin)
      ..failure = const ApiException(
        'Neispravan zahtjev.',
        fieldErrors: {
          'username': ['Poruka servera.'],
        },
      );
    await pumpApp(tester, auth);
    await signIn(tester);
    expect(find.text('Poruka servera.'), findsOneWidget);

    auth.failure = null;
    await tester.tap(find.text('Prijavi se'));
    await tester.pumpAndSettle();

    expect(find.text('Ime Prezime'), findsOneWidget);
  });

  testWidgets('an error for no visible field is still shown', (tester) async {
    final auth = FakeAuthService(AppRoles.admin)
      ..failure = const ApiException(
        'Neispravan zahtjev.',
        fieldErrors: {
          'body': ['x'],
        },
      );
    await pumpApp(tester, auth);

    await signIn(tester);

    expect(find.text('Neispravan zahtjev.'), findsOneWidget);
  });

  testWidgets('a client is refused with a clear message', (tester) async {
    await pumpApp(tester, FakeAuthService(AppRoles.client));

    await signIn(tester);

    expect(find.text(adminOnlyMessage), findsOneWidget);
    expect(find.text('Prijavi se'), findsOneWidget);
  });

  testWidgets('an admin signs in and logs out after confirming', (
    tester,
  ) async {
    await pumpApp(tester, FakeAuthService(AppRoles.admin));
    await signIn(tester);
    expect(find.text('Ime Prezime'), findsOneWidget);

    await tester.tap(find.text('Odjava'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Odjavi se'));
    await tester.pumpAndSettle();

    expect(find.text('Prijavi se'), findsOneWidget);
    expect(find.text(SessionController.loggedOutMessage), findsOneWidget);
  });
}
