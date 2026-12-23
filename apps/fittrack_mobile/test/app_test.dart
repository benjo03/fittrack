import 'dart:async';

import 'package:fittrack_mobile/app.dart';
import 'package:fittrack_mobile/screens/new_password_screen.dart';
import 'package:fittrack_mobile/screens/trainer_home_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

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

User user(String role, [String? verification]) => User(
  username: 'u',
  email: 'u@fittrack.test',
  firstName: 'Ime',
  lastName: 'Prezime',
  role: role,
  trainerVerificationStatus: verification,
);

class FakeAuthService implements AuthService {
  User signedInUser = user(AppRoles.client);

  /// Runs before the user is returned; used to lose the session.
  void Function()? onCurrentUser;

  @override
  Future<AuthResponse> login(String username, String password) async =>
      AuthResponse(token: 'token', user: signedInUser);

  @override
  Future<User> currentUser() async {
    onCurrentUser?.call();
    return signedInUser;
  }

  @override
  Future<void> logout() async {}
}

class FakeAccountService implements AccountService {
  ApiException? failure;
  User registered = user(AppRoles.client);
  int codeRequests = 0;

  /// While set, sending a form does not finish until it is completed.
  Completer<void>? gate;
  String? sentCode;

  Future<AuthResponse> _register() async {
    await gate?.future;
    _failIfAsked();
    return AuthResponse(token: 'token', user: registered);
  }

  void _failIfAsked() {
    final error = failure;
    if (error != null) {
      throw error;
    }
  }

  @override
  Future<AuthResponse> registerClient(Registration registration) => _register();

  @override
  Future<AuthResponse> registerTrainer(
    Registration registration, {
    required String bio,
  }) => _register();

  @override
  Future<String> requestPasswordCode(String email) async {
    await gate?.future;
    codeRequests++;
    return 'Kod je poslan.';
  }

  @override
  Future<void> resetPassword({
    required String email,
    required String code,
    required String newPassword,
    required String confirmPassword,
  }) async {
    sentCode = code;
    await gate?.future;
    _failIfAsked();
  }
}

class App {
  final auth = FakeAuthService();
  final accounts = FakeAccountService();
  final client = ApiClient(baseUrl: 'http://api.test');

  Future<void> pump(WidgetTester tester, {String? storedToken}) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.625;
    addTearDown(tester.view.reset);

    final session = SessionController(
      client: client,
      authService: auth,
      storage: MemoryTokenStorage(storedToken),
      allowedRoles: const {AppRoles.trainer, AppRoles.client},
      roleRefusedMessage: mobileRolesMessage,
    );
    await tester.pumpWidget(
      FitTrackMobileApp(session: session, accounts: accounts, client: client),
    );
    await session.restore();
    await tester.pumpAndSettle();
  }
}

Future<void> tap(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder);
  await tester.pumpAndSettle();
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

Future<void> tapText(WidgetTester tester, String text) =>
    tap(tester, find.text(text));

Future<void> enter(WidgetTester tester, String label, String value) async {
  await tester.enterText(find.widgetWithText(TextFormField, label), value);
  await tester.pump();
}

Future<void> openRegistration(WidgetTester tester, String role) async {
  await tapText(tester, 'Registrujte se');
  await tapText(tester, role);
}

Future<void> fillRegistration(WidgetTester tester) async {
  await enter(tester, 'Korisničko ime', 'novi');
  await enter(tester, 'Ime', 'Ime');
  await enter(tester, 'Prezime', 'Prezime');
  await enter(tester, 'E-mail', 'novi@fittrack.test');
  await enter(tester, 'Lozinka', 'lozinka1');
  await enter(tester, 'Potvrda lozinke', 'lozinka1');
}

Future<void> openNewPassword(WidgetTester tester) async {
  await tapText(tester, 'Zaboravili ste lozinku?');
  await enter(tester, 'E-mail', 'u@fittrack.test');
  await tapText(tester, 'Pošalji kod');
}

Future<void> submitNewPassword(WidgetTester tester) async {
  await tester.enterText(
    find.descendant(
      of: find.byType(CodeInput),
      matching: find.byType(TextField),
    ),
    '123456',
  );
  await tester.pump();
  await enter(tester, 'Nova lozinka', 'lozinka1');
  await enter(tester, 'Potvrda lozinke', 'lozinka1');
  await tapText(tester, 'Promijeni lozinku');
}

void main() {
  testWidgets('the application is dark', (tester) async {
    await App().pump(tester);

    final context = tester.element(find.text('Prijavi se'));

    expect(Theme.of(context).brightness, Brightness.dark);
  });

  testWidgets('a client registration shows every required message', (
    tester,
  ) async {
    await App().pump(tester);
    await openRegistration(tester, 'Klijent');

    await tapText(tester, 'Registruj se');

    expect(find.text('Biografija'), findsNothing);
    expect(find.text(Validators.requiredMessage), findsNWidgets(6));
  });

  testWidgets('a trainer registration also requires a biography', (
    tester,
  ) async {
    await App().pump(tester);
    await openRegistration(tester, 'Trener');

    await tapText(tester, 'Registruj se');

    expect(find.text(Validators.requiredMessage), findsNWidgets(7));
  });

  testWidgets('a taken e-mail is shown under its field', (tester) async {
    final app = App();
    app.accounts.failure = const ApiException(
      'Zauzeto.',
      fieldErrors: {
        'email': ['E-mail je već registrovan.'],
      },
    );
    await app.pump(tester);
    await openRegistration(tester, 'Klijent');
    await fillRegistration(tester);

    await tapText(tester, 'Registruj se');

    expect(find.text('E-mail je već registrovan.'), findsOneWidget);
    expect(find.text('Zauzeto.'), findsNothing);
  });

  testWidgets('a registered trainer lands on the pending state', (
    tester,
  ) async {
    final app = App();
    app.accounts.registered = user(
      AppRoles.trainer,
      TrainerVerificationStatuses.pending,
    );
    await app.pump(tester);
    await openRegistration(tester, 'Trener');
    await fillRegistration(tester);
    await enter(tester, 'Biografija', 'Trener s iskustvom.');

    await tapText(tester, 'Registruj se');

    expect(
      find.text('Vaš nalog čeka verifikaciju administratora.'),
      findsOneWidget,
    );
    expect(find.text('Nalog je kreiran. Dobro došli, Ime.'), findsOneWidget);
    expect(find.text('Registracija trenera'), findsNothing);
  });

  testWidgets('leaving a filled registration asks first', (tester) async {
    await App().pump(tester);
    await openRegistration(tester, 'Klijent');
    await enter(tester, 'Ime', 'Ime');

    await tap(tester, find.byTooltip('Zatvori'));
    expect(find.text('Odbaciti unesene podatke?'), findsOneWidget);
    await tapText(tester, 'Otkaži');
    expect(find.text('Registracija klijenta'), findsOneWidget);

    await tap(tester, find.byTooltip('Nazad'));
    await tapText(tester, 'Odbaci');
    expect(find.text('Registracija klijenta'), findsNothing);
    expect(find.text('Klijent'), findsOneWidget);
  });

  Future<void> expectBlocked(WidgetTester tester, String reason) async {
    final buttons = find.byTooltip(reason);
    // Back, X and the submit button, all disabled with the same reason.
    expect(buttons, findsNWidgets(3));
    for (final button in tester.widgetList<IconButton>(
      find.byType(IconButton),
    )) {
      expect(button.onPressed, isNull);
    }
    await tester.binding.handlePopRoute();
    await tester.pump();
    expect(find.text('Odbaciti unesene podatke?'), findsNothing);
  }

  Future<void> send(WidgetTester tester, String button) async {
    await tester.ensureVisible(find.text(button));
    await tester.pumpAndSettle();
    await tester.tap(find.text(button));
    await tester.pump();
  }

  testWidgets('a registration being sent cannot be left', (tester) async {
    final app = App()..accounts.gate = Completer<void>();
    await app.pump(tester);
    await openRegistration(tester, 'Klijent');
    await fillRegistration(tester);

    await send(tester, 'Registruj se');

    await expectBlocked(tester, 'Registracija je u toku.');
    expect(find.text('Registracija klijenta'), findsOneWidget);
    app.accounts.gate!.complete();
    await tester.pumpAndSettle();
    expect(find.text('Zdravo, Ime!'), findsOneWidget);
  });

  testWidgets('a code request being sent cannot be left', (tester) async {
    final app = App()..accounts.gate = Completer<void>();
    await app.pump(tester);
    await tapText(tester, 'Zaboravili ste lozinku?');
    await enter(tester, 'E-mail', 'u@fittrack.test');

    await send(tester, 'Pošalji kod');

    await expectBlocked(tester, 'Slanje je u toku.');
    expect(find.text('Zaboravljena lozinka'), findsOneWidget);
    app.accounts.gate!.complete();
    await tester.pumpAndSettle();
    expect(find.text('Nova lozinka'), findsWidgets);
  });

  testWidgets('a password change being sent cannot be left', (tester) async {
    final app = App();
    await app.pump(tester);
    await openNewPassword(tester);
    app.accounts.gate = Completer<void>();
    await tester.enterText(
      find.descendant(
        of: find.byType(CodeInput),
        matching: find.byType(TextField),
      ),
      '123456',
    );
    await enter(tester, 'Nova lozinka', 'lozinka1');
    await enter(tester, 'Potvrda lozinke', 'lozinka1');

    await send(tester, 'Promijeni lozinku');

    await expectBlocked(tester, 'Promjena je u toku.');
    app.accounts.gate!.complete();
    await tester.pumpAndSettle();
    expect(find.text(NewPasswordScreen.changedMessage), findsOneWidget);
  });

  testWidgets('leaving with a typed e-mail asks first', (tester) async {
    await App().pump(tester);
    await tapText(tester, 'Zaboravili ste lozinku?');
    await enter(tester, 'E-mail', 'u@');

    await tap(tester, find.byTooltip('Nazad'));
    expect(find.text('Odbaciti unesene podatke?'), findsOneWidget);
    await tapText(tester, 'Otkaži');
    expect(find.text('Zaboravljena lozinka'), findsOneWidget);

    await tap(tester, find.byTooltip('Zatvori'));
    await tapText(tester, 'Odbaci');
    expect(find.text('Zaboravljena lozinka'), findsNothing);
  });

  testWidgets('an empty e-mail field is left without asking', (tester) async {
    await App().pump(tester);
    await tapText(tester, 'Zaboravili ste lozinku?');

    await tap(tester, find.byTooltip('Nazad'));

    expect(find.text('Odbaciti unesene podatke?'), findsNothing);
    expect(find.text('Zaboravljena lozinka'), findsNothing);
  });

  testWidgets('a password is reset with the code', (tester) async {
    final app = App();
    await app.pump(tester);
    await openNewPassword(tester);
    expect(find.text('Kod je poslan.'), findsOneWidget);

    await submitNewPassword(tester);

    expect(app.accounts.sentCode, '123456');
    expect(find.text(NewPasswordScreen.changedMessage), findsOneWidget);
    expect(find.text('Prijavi se'), findsOneWidget);
  });

  testWidgets('a wrong code keeps the form with the server message', (
    tester,
  ) async {
    final app = App();
    app.accounts.failure = const ApiException(
      'Kod nije ispravan ili je istekao.',
    );
    await app.pump(tester);
    await openNewPassword(tester);

    await submitNewPassword(tester);

    expect(find.text('Kod nije ispravan ili je istekao.'), findsOneWidget);
    expect(find.text('Promijeni lozinku'), findsOneWidget);
  });

  testWidgets('a new code can be asked for after a minute', (tester) async {
    final app = App();
    await app.pump(tester);
    await openNewPassword(tester);
    final button = find.widgetWithText(TextButton, 'Pošalji novi kod');
    expect(tester.widget<TextButton>(button).onPressed, isNull);
    expect(find.textContaining('Novi kod možete zatražiti za'), findsOneWidget);

    for (var i = 0; i < NewPasswordScreen.resendDelaySeconds; i++) {
      await tester.pump(const Duration(seconds: 1));
    }
    await tap(tester, button);

    expect(app.accounts.codeRequests, 2);
    expect(tester.widget<TextButton>(button).onPressed, isNull);
  });

  testWidgets('a verified and a rejected trainer see their state', (
    tester,
  ) async {
    for (final (status, message) in [
      (
        TrainerVerificationStatuses.verified,
        'Vaš trenerski nalog je verifikovan.',
      ),
      (
        TrainerVerificationStatuses.rejected,
        'Verifikacija trenerskog naloga je odbijena.',
      ),
    ]) {
      final app = App()..auth.signedInUser = user(AppRoles.trainer, status);
      await app.pump(tester, storedToken: 'saved');

      expect(find.text(message), findsOneWidget);
      expect(find.text('Provjeri status'), findsNothing);
      await tester.pumpWidget(const SizedBox());
    }
  });

  testWidgets('checking the status shows the new state', (tester) async {
    final app = App()
      ..auth.signedInUser = user(
        AppRoles.trainer,
        TrainerVerificationStatuses.pending,
      );
    await app.pump(tester, storedToken: 'saved');
    await tapText(tester, 'Provjeri status');
    expect(find.text(TrainerHomeScreen.unchangedMessage), findsOneWidget);

    app.auth.signedInUser = user(
      AppRoles.trainer,
      TrainerVerificationStatuses.verified,
    );
    await tapText(tester, 'Provjeri status');

    expect(find.text('Vaš trenerski nalog je verifikovan.'), findsOneWidget);
  });

  testWidgets('a client has "Moji planovi" and a trainer has "Zahtjevi"', (
    tester,
  ) async {
    final client = App();
    await client.pump(tester, storedToken: 'saved');
    expect(find.text('Moji planovi'), findsOneWidget);
    expect(find.text('Zahtjevi'), findsNothing);
    await tester.pumpWidget(const SizedBox());

    final trainer = App()
      ..auth.signedInUser = user(
        AppRoles.trainer,
        TrainerVerificationStatuses.verified,
      );
    await trainer.pump(tester, storedToken: 'saved');
    expect(find.text('Zahtjevi'), findsOneWidget);
    expect(find.text('Klijenti'), findsOneWidget);
    expect(find.text('Moji planovi'), findsNothing);
  });

  testWidgets('an admin is refused', (tester) async {
    final app = App()..auth.signedInUser = user(AppRoles.admin);
    await app.pump(tester);
    await enter(tester, 'Korisničko ime', 'u');
    await enter(tester, 'Lozinka', 'p');

    await tapText(tester, 'Prijavi se');

    expect(find.text(mobileRolesMessage), findsOneWidget);
  });

  testWidgets('a client logs out after confirming', (tester) async {
    final app = App();
    await app.pump(tester, storedToken: 'saved');
    expect(find.text('Zdravo, Ime!'), findsOneWidget);

    await tapText(tester, 'Nalog');
    expect(find.text('u@fittrack.test'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Odjava'), 200);
    // The welcome message covers the lower part of the screen until it closes.
    await tester.pump(const Duration(seconds: 6));
    await tester.pumpAndSettle();
    await tapText(tester, 'Odjava');
    await tapText(tester, 'Odjavi se');

    expect(find.text('Prijavi se'), findsOneWidget);
    expect(find.text(SessionController.loggedOutMessage), findsOneWidget);
  });

  testWidgets('a lost session returns to the login', (tester) async {
    final app = App()
      ..auth.signedInUser = user(
        AppRoles.trainer,
        TrainerVerificationStatuses.pending,
      );
    await app.pump(tester, storedToken: 'saved');
    // What the API client does when the server answers 401.
    app.auth.onCurrentUser = () {
      app.client.onUnauthorized!();
      throw const ApiException('x', statusCode: 401);
    };

    await tapText(tester, 'Provjeri status');

    expect(find.text('Prijavi se'), findsOneWidget);
    expect(find.text(SessionController.expiredMessage), findsOneWidget);
  });
}
