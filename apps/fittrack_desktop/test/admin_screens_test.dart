import 'package:fittrack_desktop/screens/trainer_verifications_screen.dart';
import 'package:fittrack_desktop/screens/user_form_page.dart';
import 'package:fittrack_desktop/screens/users_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

class FakeVerificationService extends TrainerVerificationService {
  FakeVerificationService() : super(ApiClient(baseUrl: 'http://api.test'));

  final requests = <TrainerVerification>[
    TrainerVerification(
      id: 5,
      trainerName: 'Amar Test',
      username: 'trainer1',
      email: 'trainer1@example.com',
      status: TrainerVerificationStatuses.pending,
      submittedAt: DateTime.utc(2026, 12, 1, 8),
      bio: 'Trener s iskustvom.',
    ),
  ];
  final statuses = <String?>[];
  final verified = <int>[];
  final rejected = <(int, String)>[];
  ApiException? rejectFailure;

  @override
  Future<PagedResult<TrainerVerification>> list({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async {
    statuses.add(status);
    final found = requests.where((item) => item.status == status).toList();
    return PagedResult(
      items: found,
      page: 1,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  TrainerVerification _decide(int id, String status, String? reason) {
    final index = requests.indexWhere((item) => item.id == id);
    final old = requests[index];
    final decided = TrainerVerification(
      id: old.id,
      trainerName: old.trainerName,
      username: old.username,
      email: old.email,
      status: status,
      submittedAt: old.submittedAt,
      reviewedByName: 'Admin Test',
      reviewedAt: DateTime.utc(2026, 12, 2),
      rejectionReason: reason,
    );
    requests[index] = decided;
    return decided;
  }

  @override
  Future<TrainerVerification> verify(int id) async {
    verified.add(id);
    return _decide(id, TrainerVerificationStatuses.verified, null);
  }

  @override
  Future<TrainerVerification> reject(int id, String reason) async {
    final failure = rejectFailure;
    if (failure != null) {
      throw failure;
    }
    rejected.add((id, reason));
    return _decide(id, TrainerVerificationStatuses.rejected, reason);
  }
}

class FakeUserService extends AdminUserService {
  FakeUserService() : super(ApiClient(baseUrl: 'http://api.test'));

  final users = <AdminUser>[
    AdminUser(
      id: 1,
      username: 'boss',
      firstName: 'Admin',
      lastName: 'Test',
      email: 'boss@example.com',
      role: AppRoles.admin,
      isActive: true,
      createdAt: DateTime.utc(2026, 12, 1),
    ),
    AdminUser(
      id: 2,
      username: 'client1',
      firstName: 'Kemal',
      lastName: 'Novi',
      email: 'kemal@example.com',
      role: AppRoles.client,
      isActive: true,
      createdAt: DateTime.utc(2026, 12, 1),
    ),
  ];
  final roles = <String?>[];
  final deactivated = <int>[];
  final updated = <String>[];
  final passwords = <String>[];

  @override
  Future<PagedResult<AdminUser>> list({
    required int page,
    required int pageSize,
    String search = '',
    String? role,
  }) async {
    roles.add(role);
    final found = users.where((user) => role == null || user.role == role);
    return PagedResult(
      items: found.toList(),
      page: 1,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<AdminUser> update(
    int id, {
    required String firstName,
    required String lastName,
    required String email,
    String? phoneNumber,
    String? bio,
  }) async {
    updated.add(email);
    return users.firstWhere((user) => user.id == id);
  }

  @override
  Future<void> changePassword(
    int id, {
    required String newPassword,
    required String confirmPassword,
  }) async => passwords.add(newPassword);

  @override
  Future<AdminUser> setActive(int id, {required bool isActive}) async {
    deactivated.add(id);
    return users.firstWhere((user) => user.id == id);
  }
}

Future<void> pumpApp(WidgetTester tester, Widget home) async {
  tester.view.physicalSize = const Size(1400, 900);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: home,
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  group('trainer verifications', () {
    testWidgets('pending requests show the trainer and no ids', (tester) async {
      final service = FakeVerificationService();
      await pumpApp(tester, TrainerVerificationsScreen(service: service));

      expect(service.statuses.last, TrainerVerificationStatuses.pending);
      expect(find.text('Amar Test'), findsOneWidget);
      expect(find.textContaining('trainer1@example.com'), findsOneWidget);
      expect(find.text('Verifikuj'), findsOneWidget);
      expect(find.text('5'), findsNothing);
    });

    testWidgets(
      'a request singled out by a notification is pinned once and highlighted',
      (tester) async {
        final service = FakeVerificationService();
        final focus = service.requests.single;
        await pumpApp(
          tester,
          TrainerVerificationsScreen(service: service, focus: focus),
        );

        expect(find.text('Amar Test'), findsOneWidget);
        final tile = tester.widget<ListTile>(find.byType(ListTile));
        expect(tile.tileColor, isNotNull);
        expect(find.text('Verifikuj'), findsOneWidget);
        expect(service.verified, isEmpty);
      },
    );

    testWidgets('the pin goes away when the tab changes', (tester) async {
      final service = FakeVerificationService();
      final focus = service.requests.single;
      await pumpApp(
        tester,
        TrainerVerificationsScreen(service: service, focus: focus),
      );

      await tester.tap(find.text('Odbijeni'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Na čekanju'));
      await tester.pumpAndSettle();

      final tile = tester.widget<ListTile>(find.byType(ListTile));
      expect(tile.tileColor, isNull);
    });

    testWidgets('rejecting needs a reason and shows it under the field', (
      tester,
    ) async {
      final service = FakeVerificationService();
      await pumpApp(tester, TrainerVerificationsScreen(service: service));

      await tester.tap(find.text('Odbij'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(
        find.text(Validators.rejectionReasonRequiredMessage),
        findsOneWidget,
      );
      expect(service.rejected, isEmpty);

      await tester.enterText(find.byType(TextFormField), 'a' * 1001);
      await tester.tap(find.text('Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(
        find.text(Validators.rejectionReasonTooLongMessage),
        findsOneWidget,
      );
      expect(service.rejected, isEmpty);
    });

    testWidgets('a rejection with a reason moves the request to its tab', (
      tester,
    ) async {
      final service = FakeVerificationService();
      await pumpApp(tester, TrainerVerificationsScreen(service: service));

      await tester.tap(find.text('Odbij'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField), 'Nedostaju dokazi.');
      await tester.tap(find.text('Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(service.rejected.single, (5, 'Nedostaju dokazi.'));
      expect(find.text('Trener Amar Test je odbijen.'), findsOneWidget);
      expect(find.text('Nema trenera u ovoj grupi.'), findsOneWidget);

      await tester.tap(find.text('Odbijeni'));
      await tester.pumpAndSettle();

      expect(
        find.textContaining('Razlog odbijanja: Nedostaju dokazi.'),
        findsOneWidget,
      );
    });

    testWidgets('a server message about the reason stays in the dialog', (
      tester,
    ) async {
      final service = FakeVerificationService()
        ..rejectFailure = const ApiException(
          'Razlog odbijanja je obavezan.',
          fieldErrors: {
            'reason': ['Server: razlog nije prihvaćen.'],
          },
        );
      await pumpApp(tester, TrainerVerificationsScreen(service: service));

      await tester.tap(find.text('Odbij'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField), 'Razlog');
      await tester.tap(find.text('Odbij zahtjev'));
      await tester.pumpAndSettle();

      expect(find.text('Server: razlog nije prihvaćen.'), findsOneWidget);
      expect(find.text('Odbij zahtjev'), findsOneWidget);
    });

    testWidgets('verifying asks for confirmation first', (tester) async {
      final service = FakeVerificationService();
      await pumpApp(tester, TrainerVerificationsScreen(service: service));

      await tester.tap(find.text('Verifikuj'));
      await tester.pumpAndSettle();
      expect(service.verified, isEmpty);

      await tester.tap(find.text('Otkaži'));
      await tester.pumpAndSettle();
      expect(service.verified, isEmpty);

      await tester.tap(find.text('Verifikuj'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(FilledButton, 'Verifikuj').last);
      await tester.pumpAndSettle();

      expect(service.verified, [5]);
      expect(find.text('Trener Amar Test je verifikovan.'), findsOneWidget);
    });
  });

  group('users', () {
    testWidgets('the own account cannot be deactivated and says why', (
      tester,
    ) async {
      final service = FakeUserService();
      await pumpApp(
        tester,
        UsersScreen(service: service, currentUsername: 'boss'),
      );

      final buttons = tester
          .widgetList<IconButton>(
            find.widgetWithIcon(IconButton, Icons.person_off_outlined),
          )
          .toList();

      expect(buttons.first.onPressed, isNull);
      expect(buttons.first.tooltip, 'Ne možete deaktivirati vlastiti račun.');
      expect(buttons.last.onPressed, isNotNull);
    });

    testWidgets('the role filter is sent to the server', (tester) async {
      final service = FakeUserService();
      await pumpApp(
        tester,
        UsersScreen(service: service, currentUsername: 'boss'),
      );

      await tester.tap(find.byType(DropdownButtonFormField<String?>));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Klijent').last);
      await tester.pumpAndSettle();

      expect(service.roles.last, AppRoles.client);
      expect(find.text('Kemal Novi'), findsOneWidget);
      expect(find.text('Admin Test'), findsNothing);
    });

    testWidgets('deactivating asks for confirmation', (tester) async {
      final service = FakeUserService();
      await pumpApp(
        tester,
        UsersScreen(service: service, currentUsername: 'boss'),
      );

      await tester.tap(find.byIcon(Icons.person_off_outlined).last);
      await tester.pumpAndSettle();
      expect(service.deactivated, isEmpty);

      await tester.tap(find.widgetWithText(FilledButton, 'Deaktiviraj'));
      await tester.pumpAndSettle();

      expect(service.deactivated, [2]);
      expect(find.text('Korisnik Kemal Novi je deaktiviran.'), findsOneWidget);
    });
  });

  group('user form', () {
    Future<FakeUserService> pumpForm(WidgetTester tester) async {
      final service = FakeUserService();
      await pumpApp(
        tester,
        UserFormPage(
          service: service,
          user: service.users.last,
          isOwnAccount: false,
        ),
      );
      return service;
    }

    testWidgets('the password fields appear only with the switch', (
      tester,
    ) async {
      await pumpForm(tester);

      expect(find.text('Nova lozinka'), findsNothing);
      expect(find.text('Trenutna lozinka'), findsNothing);

      await tester.tap(find.byType(Switch));
      await tester.pumpAndSettle();

      expect(find.text('Nova lozinka'), findsOneWidget);
      expect(find.text('Potvrda nove lozinke'), findsOneWidget);
      expect(find.text('Trenutna lozinka'), findsNothing);
      expect(find.text('Stara lozinka'), findsNothing);
    });

    testWidgets('saving without the switch does not touch the password', (
      tester,
    ) async {
      final service = await pumpForm(tester);

      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.updated, ['kemal@example.com']);
      expect(service.passwords, isEmpty);
    });

    testWidgets('a weak new password is refused before sending', (
      tester,
    ) async {
      final service = await pumpForm(tester);

      await tester.tap(find.byType(Switch));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Nova lozinka'),
        'kratka',
      );
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(find.text(Validators.passwordMessage), findsOneWidget);
      expect(service.updated, isEmpty);
      expect(service.passwords, isEmpty);
    });

    testWidgets('an invalid e-mail shows the format under the field', (
      tester,
    ) async {
      final service = await pumpForm(tester);

      await tester.enterText(
        find.widgetWithText(TextFormField, 'E-mail'),
        'nije-email',
      );
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(find.text(Validators.emailMessage), findsOneWidget);
      expect(service.updated, isEmpty);
    });
  });
}
