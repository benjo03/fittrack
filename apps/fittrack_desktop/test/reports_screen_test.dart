import 'dart:io';
import 'dart:typed_data';

import 'package:fittrack_desktop/reports/report_output.dart';
import 'package:fittrack_desktop/screens/reports_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:printing/printing.dart';

final _generatedAt = DateTime.utc(2026, 12, 23, 10, 5);

class FakeReportService extends ReportService {
  FakeReportService() : super(ApiClient(baseUrl: 'http://api.test'));

  final revenueCalls = <(DateTime, DateTime, int?)>[];
  final activityCalls = <String>[];
  String? failure;
  Object? thrown;

  @override
  Future<RevenueReport> revenue({
    required DateTime from,
    required DateTime to,
    int? trainerId,
  }) async {
    revenueCalls.add((from, to, trainerId));
    final error = thrown;
    if (error != null) {
      throw error;
    }
    final message = failure;
    if (message != null) {
      throw ApiException(message);
    }
    return RevenueReport(
      rows: const [
        RevenueReportRow(
          year: 2026,
          month: 3,
          trainerName: 'Đorđe Šćekić',
          revenue: 130,
          soldPlans: 2,
        ),
      ],
      totalRevenue: 130,
      totalSoldPlans: 2,
      generatedAt: _generatedAt,
    );
  }

  @override
  Future<UserActivityReport> userActivity({
    required DateTime from,
    required DateTime to,
    String search = '',
  }) async {
    activityCalls.add(search);
    return UserActivityReport(
      rows: const [],
      totalCompletedWorkouts: 0,
      totalHealthLogs: 0,
      totalPlansInPeriod: 0,
      generatedAt: _generatedAt,
    );
  }
}

class FakeUserService extends AdminUserService {
  FakeUserService() : super(ApiClient(baseUrl: 'http://api.test'));

  String? failure;

  @override
  Future<PagedResult<AdminUser>> list({
    required int page,
    required int pageSize,
    String search = '',
    String? role,
  }) async {
    final message = failure;
    if (message != null) {
      throw ApiException(message);
    }
    return PagedResult(
      items: [
        AdminUser(
          id: 7,
          username: 'trainer',
          firstName: 'Amar',
          lastName: 'Trener',
          email: 'trainer@example.com',
          role: AppRoles.trainer,
          isActive: true,
          createdAt: _generatedAt,
        ),
      ],
      page: 1,
      pageSize: pageSize,
      totalCount: 1,
      totalPages: 1,
    );
  }
}

class FakeOutput extends ReportOutput {
  final saved = <(Uint8List, String)>[];
  final printed = <Uint8List>[];
  bool cancelSave = false;
  bool failSave = false;
  bool failPrint = false;

  @override
  Future<bool> save(Uint8List bytes, String fileName) async {
    if (failSave) {
      throw const FileSystemException(
        'Cannot open file',
        r'C:\Users\someone\report.pdf',
        OSError('in use', 32),
      );
    }
    saved.add((bytes, fileName));
    return !cancelSave;
  }

  @override
  Future<void> printDocument(Uint8List bytes, String name) async {
    if (failPrint) {
      throw StateError('printer');
    }
    printed.add(bytes);
  }
}

class Harness {
  final reports = FakeReportService();
  final users = FakeUserService();
  final output = FakeOutput();
  final previewed = <Uint8List>[];

  Future<void> pump(WidgetTester tester) async {
    tester.view.physicalSize = const Size(1200, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        home: ReportsScreen(
          service: reports,
          users: users,
          output: output,
          preview: (bytes) {
            previewed.add(bytes);
            return const Text('pregled');
          },
          now: () => DateTime(2026, 12, 23, 15),
        ),
      ),
    );
    await tester.pump();
  }
}

FilledButton button(WidgetTester tester, String label) =>
    tester.widget<FilledButton>(find.widgetWithText(FilledButton, label));

/// Building a PDF reads the fonts, which needs real time.
Future<void> generate(WidgetTester tester, {String until = 'pregled'}) async {
  await tester.tap(find.widgetWithText(FilledButton, 'Generiši'));
  await tester.pump();
  for (var i = 0; i < 100 && find.text(until).evaluate().isEmpty; i++) {
    await tester.runAsync(
      () => Future<void>.delayed(const Duration(milliseconds: 50)),
    );
    await tester.pump();
  }
  expect(find.text(until), findsOneWidget);
}

void main() {
  testWidgets('the preview limits how wide a page gets', (tester) async {
    await tester.pumpWidget(
      MaterialApp(home: ReportsScreen.pdfPreview(Uint8List(0))),
    );

    expect(
      tester.widget<PdfPreview>(find.byType(PdfPreview)).maxPageWidth,
      ReportsScreen.previewPageMaxWidth,
    );
  });

  testWidgets('save and print wait for a report and then use its bytes', (
    tester,
  ) async {
    final harness = Harness();
    await harness.pump(tester);

    expect(button(tester, 'Sačuvaj PDF').onPressed, isNull);
    expect(button(tester, 'Štampaj').onPressed, isNull);
    expect(find.byTooltip(ReportsScreen.generateFirstReason), findsNWidgets(2));

    await generate(tester);
    expect(harness.reports.revenueCalls, [
      (DateTime(2025, 12, 24), DateTime(2026, 12, 23), null),
    ]);

    await tester.tap(find.text('Sačuvaj PDF'));
    await tester.pump();
    await tester.tap(find.text('Štampaj'));
    await tester.pump();

    final (bytes, fileName) = harness.output.saved.single;
    expect(fileName, 'fittrack-prihodi-2025-12-24_2026-12-23.pdf');
    expect(bytes, same(harness.previewed.last));
    expect(harness.output.printed.single, same(bytes));
    expect(find.text(ReportsScreen.savedMessage), findsOneWidget);
  });

  testWidgets('a cancelled save says nothing and a failed one says why', (
    tester,
  ) async {
    final harness = Harness()..output.cancelSave = true;
    await harness.pump(tester);
    await generate(tester);

    await tester.tap(find.text('Sačuvaj PDF'));
    await tester.pump();
    expect(find.byType(SnackBar), findsNothing);

    harness.output.failSave = true;
    await tester.tap(find.text('Sačuvaj PDF'));
    await tester.pump();
    expect(find.text(ReportsScreen.saveFailedMessage), findsOneWidget);
    // The log names the failure without the path.
    expect(tester.takeException(), 'FileSystemException, OS error 32');
  });

  testWidgets('a failed print is logged and says so', (tester) async {
    final harness = Harness()..output.failPrint = true;
    await harness.pump(tester);
    await generate(tester);

    await tester.tap(find.text('Štampaj'));
    await tester.pump();

    expect(find.text(ReportsScreen.printFailedMessage), findsOneWidget);
    expect(tester.takeException(), 'StateError');
    expect(button(tester, 'Štampaj').onPressed, isNotNull);
  });

  testWidgets('a changed parameter disables save and print until generated', (
    tester,
  ) async {
    final harness = Harness();
    await harness.pump(tester);
    await generate(tester);

    await tester.tap(find.text(ReportsScreen.allTrainers));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Amar Trener (trainer)').last);
    await tester.pumpAndSettle();

    expect(button(tester, 'Sačuvaj PDF').onPressed, isNull);
    expect(find.byTooltip(ReportsScreen.changedReason), findsNWidgets(2));

    await generate(tester);
    expect(harness.reports.revenueCalls.last.$3, 7);
    expect(button(tester, 'Sačuvaj PDF').onPressed, isNotNull);
  });

  testWidgets('a removed date is named under its field', (tester) async {
    final harness = Harness();
    await harness.pump(tester);

    await tester.tap(find.byTooltip('Ukloni datum "Od"'));
    await tester.tap(find.byTooltip('Ukloni datum "Do"'));
    await tester.pump();

    expect(find.text(ReportValidators.fromRequiredMessage), findsOneWidget);
    expect(find.text(ReportValidators.toRequiredMessage), findsOneWidget);
    expect(button(tester, 'Generiši').onPressed, isNull);
    expect(find.byTooltip(ReportsScreen.invalidReason), findsOneWidget);
  });

  testWidgets('the activity report is searched and saved under its own name', (
    tester,
  ) async {
    final harness = Harness();
    await harness.pump(tester);

    await tester.tap(find.text('Aktivnost korisnika'));
    await tester.pump();
    await tester.enterText(find.byType(TextFormField), ' ana ');
    await tester.pump();
    await generate(tester);
    await tester.tap(find.text('Sačuvaj PDF'));
    await tester.pump();

    expect(harness.reports.activityCalls, ['ana']);
    expect(
      harness.output.saved.single.$2,
      'fittrack-aktivnost-2025-12-24_2026-12-23.pdf',
    );
  });

  testWidgets('a server error is shown and no file can be made', (
    tester,
  ) async {
    final harness = Harness()
      ..reports.failure = ReportValidators.tooManyRowsMessage;
    await harness.pump(tester);

    await generate(tester, until: ReportValidators.tooManyRowsMessage);

    expect(harness.previewed, isEmpty);
    expect(button(tester, 'Sačuvaj PDF').onPressed, isNull);
    expect(button(tester, 'Generiši').onPressed, isNotNull);
  });

  testWidgets('field messages of the server are shown', (tester) async {
    final harness = Harness()
      ..reports.thrown = const ApiException(
        'Neispravan zahtjev.',
        statusCode: 400,
        fieldErrors: {
          'to': [ReportValidators.periodTooLongMessage],
        },
      );
    await harness.pump(tester);

    await generate(tester, until: ReportValidators.periodTooLongMessage);

    expect(find.text('Neispravan zahtjev.'), findsNothing);
  });

  testWidgets('a report that cannot be built says so', (tester) async {
    final harness = Harness()..reports.thrown = TypeError();
    await harness.pump(tester);

    await generate(tester, until: ReportsScreen.generateFailedMessage);

    expect(tester.takeException(), isA<TypeError>());
    expect(button(tester, 'Generiši').onPressed, isNotNull);
  });

  testWidgets('trainers that did not load can be asked for again', (
    tester,
  ) async {
    final harness = Harness()..users.failure = ApiException.unreachableMessage;
    await harness.pump(tester);
    expect(find.text(ApiException.unreachableMessage), findsOneWidget);

    harness.users.failure = null;
    await tester.tap(find.text('Učitaj trenere ponovo'));
    await tester.pump();

    expect(find.text(ApiException.unreachableMessage), findsNothing);
  });
}
