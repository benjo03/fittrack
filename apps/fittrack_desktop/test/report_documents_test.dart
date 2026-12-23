import 'dart:async';
import 'dart:convert';

import 'package:fittrack_desktop/reports/report_documents.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  UserActivityReport report(int count) => UserActivityReport(
    rows: [
      for (var i = 0; i < count; i++)
        UserActivityRow(
          clientName: 'Đorđe Šćekić Žunić Čavčić $i',
          username: 'klijent$i',
          isActive: i.isEven,
          completedWorkouts: i,
          healthLogs: i,
          plansInPeriod: 1,
        ),
    ],
    totalCompletedWorkouts: count,
    totalHealthLogs: count,
    totalPlansInPeriod: count,
    generatedAt: DateTime.utc(2026, 12, 23, 10, 5),
  );

  test(
    'a long report has Bosnian letters and more than twenty pages',
    () async {
      final printed = <String>[];
      final bytes = await runZoned(
        () async {
          final document = await buildUserActivityDocument(
            report(ReportValidators.maxRows),
            from: DateTime(2026),
            to: DateTime(2026, 3, 31),
            search: '',
          );
          expect(document.document.pdfPageList.pages.length, greaterThan(20));
          return document.save();
        },
        zoneSpecification: ZoneSpecification(
          print: (_, _, _, line) => printed.add(line),
        ),
      );

      expect(latin1.decode(bytes.sublist(0, 5)), '%PDF-');
      expect(latin1.decode(bytes), contains('Poppins'));
      // The package prints a warning for a letter its font does not have.
      expect(printed, isEmpty);
    },
  );
}
