import 'dart:typed_data';

import 'package:fittrack_mobile/photo/photo_picker.dart';
import 'package:fittrack_mobile/screens/account_screen.dart';
import 'package:fittrack_mobile/screens/change_password_page.dart';
import 'package:fittrack_mobile/screens/goal_page.dart';
import 'package:fittrack_mobile/screens/health_log_page.dart';
import 'package:fittrack_mobile/screens/profile_edit_page.dart';
import 'package:fittrack_mobile/widgets/health_card.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

class _MemoryStorage implements TokenStorage {
  String? token;

  @override
  Future<String?> read() async => token;

  @override
  Future<void> write(String value) async => token = value;

  @override
  Future<void> clear() async => token = null;
}

class _FakeAuth implements AuthService {
  _FakeAuth(this.user);

  final User user;

  @override
  Future<AuthResponse> login(String username, String password) async =>
      AuthResponse(token: 'old', user: user);

  @override
  Future<User> currentUser() async => user;

  @override
  Future<void> logout() async {}
}

class _FakeProfile extends ProfileService {
  _FakeProfile(this.user) : super(workoutClient);

  User user;
  ApiException? failure;
  final updates = <Map<String, Object?>>[];
  final uploads = <String>[];

  void _failIfAsked() {
    final error = failure;
    if (error != null) {
      failure = null;
      throw error;
    }
  }

  @override
  Future<User> update({
    required String firstName,
    required String lastName,
    required String email,
    String? phoneNumber,
    String? gender,
    DateTime? dateOfBirth,
    int? heightCm,
    String? bio,
  }) async {
    _failIfAsked();
    updates.add({
      'firstName': firstName,
      'email': email,
      'phoneNumber': phoneNumber,
      'gender': gender,
      'dateOfBirth': dateOfBirth,
      'heightCm': heightCm,
      'bio': bio,
    });
    user = User(
      username: user.username,
      email: email,
      firstName: firstName,
      lastName: lastName,
      role: user.role,
      phoneNumber: phoneNumber,
      gender: gender,
      dateOfBirth: dateOfBirth,
      heightCm: heightCm,
      bio: bio,
    );
    return user;
  }

  @override
  Future<User> uploadPhoto({
    required String fileName,
    required List<int> bytes,
  }) async {
    _failIfAsked();
    uploads.add(fileName);
    return User(
      username: user.username,
      email: user.email,
      firstName: user.firstName,
      lastName: user.lastName,
      role: user.role,
      profileImageUrl: '/users/me/image?v=new',
    );
  }

  @override
  Future<AuthResponse> changePassword({
    required String currentPassword,
    required String newPassword,
    required String confirmPassword,
  }) async {
    _failIfAsked();
    return AuthResponse(token: 'renewed', user: user);
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

User _user(String role, {String? gender, DateTime? dob, int? height}) => User(
  username: 'client',
  email: 'client@example.com',
  firstName: 'Emir',
  lastName: 'Softić',
  role: role,
  gender: gender,
  dateOfBirth: dob,
  heightCm: height,
);

Future<(SessionController, _MemoryStorage)> _session(User user) async {
  final storage = _MemoryStorage();
  final client = ApiClient(baseUrl: 'http://api.test');
  final session = SessionController(
    client: client,
    authService: _FakeAuth(user),
    storage: storage,
    allowedRoles: const {AppRoles.client, AppRoles.trainer},
    roleRefusedMessage: 'refused',
  );
  await session.login('client', 'x');
  return (session, storage);
}

Future<void> _bigScreen(WidgetTester tester) async {
  tester.view.physicalSize = const Size(900, 2600);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

/// A page opened on top of a home page, so the page can pop with a result.
Widget _hosted(Widget Function(BuildContext context) open) => workoutApp(
  Builder(
    builder: (context) => Scaffold(
      body: Center(
        child: FilledButton(
          onPressed: () =>
              Navigator.of(context)
                  .push<void>(MaterialPageRoute(builder: (_) => open(context))),
          child: const Text('Otvori'),
        ),
      ),
    ),
  ),
);

Future<void> _open(WidgetTester tester) async {
  await tester.tap(find.text('Otvori'));
  await tester.pumpAndSettle();
}

HealthLogEntry _entry(int id, DateTime date, double weight, int calories) =>
    HealthLogEntry(
      id: id,
      date: date,
      weightKg: weight,
      caloriesKcal: calories,
    );

DateTime _day(int daysAgo) {
  final now = DateTime.now();
  return DateTime(now.year, now.month, now.day - daysAgo);
}

void main() {
  group('profile edit', () {
    testWidgets('a client sees the recommender fields with their helper text', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      await tester.pumpWidget(
        workoutApp(
          ProfileEditPage(
            session: session,
            user: session.user!,
            profile: _FakeProfile(session.user!),
          ),
        ),
      );

      expect(find.text('Potrebno za preporuku kalorija.'), findsNWidgets(3));
      expect(find.text('Spol'), findsOneWidget);
      expect(find.text('Datum rođenja'), findsOneWidget);
      expect(find.text('Visina (cm)'), findsOneWidget);
    });

    testWidgets('a trainer has neither the fields nor their helper text', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.trainer));
      await tester.pumpWidget(
        workoutApp(
          ProfileEditPage(
            session: session,
            user: session.user!,
            profile: _FakeProfile(session.user!),
          ),
        ),
      );

      expect(find.text('Potrebno za preporuku kalorija.'), findsNothing);
      expect(find.text('Visina (cm)'), findsNothing);
    });

    testWidgets('a height out of range shows its message under the field', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      final profile = _FakeProfile(session.user!);
      await tester.pumpWidget(
        _hosted(
          (_) => ProfileEditPage(
            session: session,
            user: session.user!,
            profile: profile,
          ),
        ),
      );
      await _open(tester);

      await tester.enterText(
        find.widgetWithText(TextFormField, 'Visina (cm)'),
        '49',
      );
      await tester.tap(find.text('Sačuvaj profil'));
      await tester.pumpAndSettle();

      expect(find.text(ProfileValidators.heightMessage), findsOneWidget);
      expect(profile.updates, isEmpty);
    });

    testWidgets('a taken e-mail from the server shows under the e-mail field', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      final profile = _FakeProfile(session.user!)
        ..failure = const ApiException(
          'E-mail je već registrovan.',
          statusCode: 409,
          fieldErrors: {
            'email': ['E-mail je već registrovan.'],
          },
        );
      await tester.pumpWidget(
        workoutApp(
          ProfileEditPage(
            session: session,
            user: session.user!,
            profile: profile,
          ),
        ),
      );

      await tester.tap(find.text('Sačuvaj profil'));
      await tester.pumpAndSettle();

      expect(find.text('E-mail je već registrovan.'), findsOneWidget);
      expect(find.byType(SnackBar), findsNothing);
    });

    testWidgets('saving updates the session, shows the message and closes', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      final profile = _FakeProfile(session.user!);
      await tester.pumpWidget(
        _hosted(
          (_) => ProfileEditPage(
            session: session,
            user: session.user!,
            profile: profile,
          ),
        ),
      );
      await _open(tester);

      await tester.enterText(
        find.widgetWithText(TextFormField, 'Visina (cm)'),
        '181',
      );
      await tester.tap(find.text('Sačuvaj profil'));
      await tester.pumpAndSettle();

      expect(profile.updates.single['heightCm'], 181);
      expect(session.user!.heightCm, 181);
      expect(find.text('Profil je sačuvan.'), findsOneWidget);
      expect(find.text('Uredi profil'), findsNothing);
    });
  });

  group('password', () {
    testWidgets('a mismatch is shown under the confirmation field', (
      tester,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      await tester.pumpWidget(
        workoutApp(
          ChangePasswordPage(
            session: session,
            profile: _FakeProfile(session.user!),
          ),
        ),
      );

      await tester.enterText(
        find.widgetWithText(TextFormField, 'Trenutna lozinka'),
        'stara1234',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Nova lozinka'),
        'nova12345',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Potvrda nove lozinke'),
        'druga12345',
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Izmijeni lozinku'));
      await tester.pumpAndSettle();

      expect(find.text(Validators.passwordsDoNotMatchMessage), findsOneWidget);
    });

    testWidgets('the renewed token keeps the user signed in', (tester) async {
      await _bigScreen(tester);
      final (session, storage) = await _session(_user(AppRoles.client));
      final profile = _FakeProfile(session.user!);
      await tester.pumpWidget(
        _hosted((_) => ChangePasswordPage(session: session, profile: profile)),
      );
      await _open(tester);

      await tester.enterText(
        find.widgetWithText(TextFormField, 'Trenutna lozinka'),
        'stara1234',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Nova lozinka'),
        'nova12345',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Potvrda nove lozinke'),
        'nova12345',
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Izmijeni lozinku'));
      await tester.pumpAndSettle();

      expect(session.status, SessionStatus.signedIn);
      expect(storage.token, 'renewed');
      expect(find.text('Lozinka je promijenjena.'), findsOneWidget);
    });

    testWidgets(
      'a wrong current password from the server shows under its field',
      (tester) async {
        await _bigScreen(tester);
        final (session, _) = await _session(_user(AppRoles.client));
        final profile = _FakeProfile(session.user!)
          ..failure = const ApiException(
            'Trenutna lozinka nije ispravna.',
            statusCode: 400,
            fieldErrors: {
              'currentPassword': ['Trenutna lozinka nije ispravna.'],
            },
          );
        await tester.pumpWidget(
          workoutApp(ChangePasswordPage(session: session, profile: profile)),
        );

        await tester.enterText(
          find.widgetWithText(TextFormField, 'Trenutna lozinka'),
          'pogresna1',
        );
        await tester.enterText(
          find.widgetWithText(TextFormField, 'Nova lozinka'),
          'nova12345',
        );
        await tester.enterText(
          find.widgetWithText(TextFormField, 'Potvrda nove lozinke'),
          'nova12345',
        );
        await tester.tap(find.widgetWithText(FilledButton, 'Izmijeni lozinku'));
        await tester.pumpAndSettle();

        expect(find.text('Trenutna lozinka nije ispravna.'), findsOneWidget);
        expect(session.status, SessionStatus.signedIn);
      },
    );
  });

  group('photo', () {
    Future<_FakeProfile> pumpAccount(
      WidgetTester tester,
      PhotoPicker picker,
    ) async {
      await _bigScreen(tester);
      final (session, _) = await _session(_user(AppRoles.client));
      final profile = _FakeProfile(session.user!);
      await tester.pumpWidget(
        workoutApp(
          Scaffold(
            body: ListenableBuilder(
              listenable: session,
              builder: (_, _) => AccountScreen(
                session: session,
                user: session.user!,
                profile: profile,
                pickPhoto: picker,
              ),
            ),
          ),
        ),
      );
      return profile;
    }

    testWidgets('a chosen photo is uploaded and the message is concrete', (
      tester,
    ) async {
      final profile = await pumpAccount(
        tester,
        () async => const PickedPhoto(fileName: 'a.jpg', bytes: [1, 2, 3]),
      );

      await tester.tap(find.text('Promijeni sliku'));
      await tester.pumpAndSettle();

      expect(profile.uploads, ['a.jpg']);
      expect(find.text('Slika profila je promijenjena.'), findsOneWidget);
    });

    testWidgets('closing the gallery sends nothing', (tester) async {
      final profile = await pumpAccount(tester, () async => null);

      await tester.tap(find.text('Promijeni sliku'));
      await tester.pumpAndSettle();

      expect(profile.uploads, isEmpty);
      expect(find.byType(SnackBar), findsNothing);
    });

    testWidgets('the server message for a refused photo is shown', (
      tester,
    ) async {
      final profile = await pumpAccount(
        tester,
        () async => const PickedPhoto(fileName: 'a.png', bytes: [1]),
      );
      profile.failure = const ApiException(
        'Sadržaj datoteke nije ispravna slika (PNG, JPEG ili WebP).',
        statusCode: 400,
      );

      await tester.tap(find.text('Promijeni sliku'));
      await tester.pumpAndSettle();

      expect(
        find.text('Sadržaj datoteke nije ispravna slika (PNG, JPEG ili WebP).'),
        findsOneWidget,
      );
    });
  });

  group('health card and log', () {
    testWidgets('the card shows the last entry and the goal', (tester) async {
      await _bigScreen(tester);
      final service = FakeHealthService(
        entries: [_entry(1, _day(1), 80.5, 2200)],
        goal: Goal(
          goalType: GoalTypes.lose,
          isCurrent: true,
          createdAt: DateTime.utc(2026, 12, 1),
        ),
      );
      await tester.pumpWidget(
        workoutApp(Scaffold(body: HealthCard(service: service))),
      );
      await tester.pumpAndSettle();

      expect(find.text('Zdravlje'), findsOneWidget);
      expect(find.textContaining('80,5 kg · 2200 kcal'), findsOneWidget);
      expect(find.text('Cilj: Smanjenje težine'), findsOneWidget);
    });

    testWidgets('a new entry is saved and shown on top without a refresh', (
      tester,
    ) async {
      await _bigScreen(tester);
      final service = FakeHealthService(
        entries: [_entry(1, _day(1), 80, 2000)],
      );
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();

      await tester.tap(find.text('Novi unos'));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Težina (kg)'),
        '79,5',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Uneseno kalorija (kcal)'),
        '2300',
      );
      await tester.tap(find.text('Sačuvaj unos'));
      await tester.pumpAndSettle();

      expect(service.calls, contains('create'));
      expect(find.textContaining('je sačuvan.'), findsOneWidget);
      final first = tester.getTopLeft(
        find.textContaining('79,5 kg · 2300 kcal'),
      );
      final second = tester.getTopLeft(
        find.textContaining('80 kg · 2000 kcal'),
      );
      expect(first.dy, lessThan(second.dy));
    });

    testWidgets('a new entry opens on the first day without an entry', (
      tester,
    ) async {
      await _bigScreen(tester);
      final service = FakeHealthService(
        entries: [_entry(1, _day(0), 80, 2000)],
      );
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();

      await tester.tap(find.text('Novi unos'));
      await tester.pumpAndSettle();

      expect(
        find.widgetWithText(TextFormField, formatDate(_day(1))),
        findsOneWidget,
      );
    });

    testWidgets('invalid values show their messages under the fields', (
      tester,
    ) async {
      await _bigScreen(tester);
      final service = FakeHealthService();
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();

      await tester.tap(find.text('Novi unos'));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Težina (kg)'),
        '19',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Uneseno kalorija (kcal)'),
        '499',
      );
      await tester.tap(find.text('Sačuvaj unos'));
      await tester.pumpAndSettle();

      expect(find.text(HealthValidators.weightMessage), findsOneWidget);
      expect(find.text(HealthValidators.caloriesMessage), findsOneWidget);
      expect(service.calls, isNot(contains('create')));
    });

    testWidgets('a day that already has an entry is reported under the date', (
      tester,
    ) async {
      await _bigScreen(tester);
      final service = FakeHealthService()
        ..failure = const ApiException(
          'Za ovaj datum već postoji unos.',
          statusCode: 409,
          fieldErrors: {
            'date': ['Za ovaj datum već postoji unos.'],
          },
        );
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();
      service.failure = null;

      await tester.tap(find.text('Novi unos'));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Težina (kg)'),
        '80',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Uneseno kalorija (kcal)'),
        '2000',
      );
      service.failure = const ApiException(
        'Za ovaj datum već postoji unos.',
        statusCode: 409,
        fieldErrors: {
          'date': ['Za ovaj datum već postoji unos.'],
        },
      );
      await tester.tap(find.text('Sačuvaj unos'));
      await tester.pumpAndSettle();

      expect(find.text('Za ovaj datum već postoji unos.'), findsOneWidget);
    });

    testWidgets('deleting asks first and then removes the entry', (
      tester,
    ) async {
      await _bigScreen(tester);
      final service = FakeHealthService(
        entries: [_entry(7, _day(1), 80, 2000)],
      );
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();

      await tester.tap(find.textContaining('80 kg · 2000 kcal'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Obriši unos'));
      await tester.pumpAndSettle();
      expect(find.text('Obrisati unos?'), findsOneWidget);
      expect(service.calls, isNot(contains('delete 7')));

      await tester.tap(find.widgetWithText(FilledButton, 'Obriši'));
      await tester.pumpAndSettle();

      expect(service.calls, contains('delete 7'));
      expect(find.textContaining('80 kg · 2000 kcal'), findsNothing);
      expect(find.textContaining('je obrisan.'), findsOneWidget);
    });

    testWidgets('the list shows no database id', (tester) async {
      await _bigScreen(tester);
      final service = FakeHealthService(
        entries: [_entry(4242, _day(1), 80, 2000)],
      );
      await tester.pumpWidget(workoutApp(HealthLogPage(service: service)));
      await tester.pumpAndSettle();

      expect(find.textContaining('4242'), findsNothing);
    });
  });

  group('goal', () {
    testWidgets(
      'saving is disabled with a reason until another goal is chosen',
      (tester) async {
        await _bigScreen(tester);
        final service = FakeHealthService(
          goal: Goal(
            goalType: GoalTypes.maintain,
            isCurrent: true,
            createdAt: DateTime.utc(2026, 12, 1),
          ),
        );
        service.storedGoals.add(service.goal!);
        await tester.pumpWidget(workoutApp(GoalPage(service: service)));
        await tester.pumpAndSettle();

        final button = tester.widget<FilledButton>(
          find.widgetWithText(FilledButton, 'Sačuvaj cilj'),
        );
        expect(button.onPressed, isNull);
        expect(
          find.byTooltip('Odabrani cilj je već postavljen.'),
          findsOneWidget,
        );
        expect(find.text('Trenutni'), findsOneWidget);

        await tester.tap(find.text('Održavanje težine').first);
        await tester.pumpAndSettle();
        await tester.tap(find.text('Povećanje težine').last);
        await tester.pumpAndSettle();
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(service.calls.where((call) => call.startsWith('goal')), [
          'goal ${GoalTypes.gain}',
        ]);
        expect(
          find.text('Cilj je promijenjen: Povećanje težine.'),
          findsOneWidget,
        );
        expect(find.text('Trenutni'), findsOneWidget);
      },
    );

    group('target', () {
      final lastEntry = HealthLogEntry(
        id: 1,
        date: DateTime(2026, 12, 20),
        weightKg: 80.5,
        caloriesKcal: 2200,
      );

      Future<FakeHealthService> open(WidgetTester tester, {Goal? goal}) async {
        await _bigScreen(tester);
        final service = FakeHealthService(entries: [lastEntry], goal: goal);
        if (goal != null) {
          service.storedGoals.add(goal);
        }
        await tester.pumpWidget(workoutApp(GoalPage(service: service)));
        await tester.pumpAndSettle();
        return service;
      }

      Future<void> choose(WidgetTester tester, String label) async {
        await tester.tap(find.byType(DropdownButtonFormField<String>));
        await tester.pumpAndSettle();
        await tester.tap(find.text(label).last);
        await tester.pumpAndSettle();
      }

      testWidgets('the fields show for lose and gain only', (tester) async {
        await open(tester);

        expect(find.text('Ciljna težina (kg)'), findsNothing);

        await choose(tester, 'Smanjenje težine');
        expect(find.text('Ciljna težina (kg)'), findsOneWidget);
        expect(find.text('Ciljni datum'), findsOneWidget);
        expect(
          find.textContaining('Posljednja unesena težina: 80,5 kg.'),
          findsOneWidget,
        );

        await choose(tester, 'Održavanje težine');
        expect(find.text('Ciljna težina (kg)'), findsNothing);
        expect(find.text('Ciljni datum'), findsNothing);
      });

      testWidgets('a weight on the wrong side of the latest one is refused', (
        tester,
      ) async {
        final service = await open(tester);
        await choose(tester, 'Smanjenje težine');

        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '81',
        );
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(
          find.text(
            'Ciljna težina mora biti manja od posljednje unesene težine '
            '(80,5 kg).',
          ),
          findsOneWidget,
        );
        expect(service.calls.where((call) => call.startsWith('goal')), isEmpty);

        await choose(tester, 'Povećanje težine');
        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '80',
        );
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(
          find.text(
            'Ciljna težina mora biti veća od posljednje unesene težine '
            '(80,5 kg).',
          ),
          findsOneWidget,
        );
      });

      testWidgets('the weight and the day come together', (tester) async {
        final service = await open(tester);
        await choose(tester, 'Smanjenje težine');

        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '75',
        );
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(find.text(GoalValidators.dateRequiredMessage), findsOneWidget);
        expect(service.calls.where((call) => call.startsWith('goal')), isEmpty);
      });

      testWidgets('a goal is saved with its weight and day and shows in the '
          'history', (tester) async {
        final service = await open(tester);
        await choose(tester, 'Smanjenje težine');
        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '75,5',
        );
        await tester.tap(find.widgetWithText(TextFormField, 'Ciljni datum'));
        await tester.pumpAndSettle();
        await tester.tap(
          find
              .descendant(
                of: find.byType(Dialog),
                matching: find.byType(TextButton),
              )
              .last,
        );
        await tester.pumpAndSettle();

        final now = DateTime.now();
        final day = DateTime(now.year, now.month, now.day + 7);
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(service.calls.where((call) => call.startsWith('goal')), [
          'goal Lose 75.5 ${formatApiDate(day)}',
        ]);
        expect(
          find.text(
            'Od ${formatDateTime(DateTime.utc(2026, 12, 21, 10))}\n'
            'Cilj: 75,5 kg do ${formatDate(day)}',
          ),
          findsOneWidget,
        );
        expect(find.text('Trenutni'), findsOneWidget);
      });

      testWidgets('a changed target alone allows saving', (tester) async {
        final day = DateTime.now();
        final goal = Goal(
          goalType: GoalTypes.lose,
          isCurrent: true,
          createdAt: DateTime.utc(2026, 12, 1),
          targetWeightKg: 75,
          targetDate: DateTime(day.year, day.month, day.day + 30),
        );
        await open(tester, goal: goal);

        FilledButton button() => tester.widget<FilledButton>(
          find.widgetWithText(FilledButton, 'Sačuvaj cilj'),
        );
        expect(button().onPressed, isNull);
        expect(find.widgetWithText(TextFormField, '75'), findsOneWidget);

        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '74',
        );
        await tester.pump();

        expect(button().onPressed, isNotNull);
      });

      testWidgets('a server message shows under its field', (tester) async {
        final service = await open(tester);
        await choose(tester, 'Smanjenje težine');
        await tester.enterText(
          find.widgetWithText(TextFormField, 'Ciljna težina (kg)'),
          '75',
        );
        await tester.tap(find.widgetWithText(TextFormField, 'Ciljni datum'));
        await tester.pumpAndSettle();
        await tester.tap(
          find
              .descendant(
                of: find.byType(Dialog),
                matching: find.byType(TextButton),
              )
              .last,
        );
        await tester.pumpAndSettle();
        service.failure = const ApiException(
          'Ciljni datum mora biti najmanje 7 dana unaprijed.',
          statusCode: 400,
          fieldErrors: {
            'targetDate': ['Ciljni datum mora biti najmanje 7 dana unaprijed.'],
          },
        );
        await tester.tap(find.text('Sačuvaj cilj'));
        await tester.pumpAndSettle();

        expect(
          find.text('Ciljni datum mora biti najmanje 7 dana unaprijed.'),
          findsOneWidget,
        );
      });
    });
  });
}
