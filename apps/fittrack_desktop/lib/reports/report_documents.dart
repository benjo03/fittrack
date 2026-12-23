import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:pdf/widgets.dart' as pw;

import 'report_pdf.dart';

String _period(DateTime from, DateTime to) =>
    'Period: ${formatDate(from)} - ${formatDate(to)}';

Future<pw.Document> buildRevenueDocument(
  RevenueReport report, {
  required DateTime from,
  required DateTime to,
  required String trainerName,
}) => ReportPdf.build(
  title: 'Izvještaj o prihodima',
  parameters: [_period(from, to), 'Trener: $trainerName'],
  generatedAt: report.generatedAt,
  table: ReportTable(
    headers: const ['Mjesec', 'Trener', 'Prodanih planova', 'Prihod'],
    rows: [
      for (final row in report.rows)
        [
          '${row.month.toString().padLeft(2, '0')}/${row.year}',
          row.trainerName,
          '${row.soldPlans}',
          PriceFormat.format(row.revenue),
        ],
    ],
    columnWidths: const [1.2, 3, 1.6, 1.6],
    numericColumns: const {2, 3},
  ),
  totals: [
    'Ukupno prodanih planova: ${report.totalSoldPlans}',
    'Ukupan prihod: ${PriceFormat.format(report.totalRevenue)}',
  ],
);

Future<pw.Document> buildUserActivityDocument(
  UserActivityReport report, {
  required DateTime from,
  required DateTime to,
  required String search,
}) => ReportPdf.build(
  title: 'Izvještaj o aktivnosti korisnika',
  parameters: [
    _period(from, to),
    'Pretraga: ${search.trim().isEmpty ? 'svi klijenti' : search.trim()}',
  ],
  generatedAt: report.generatedAt,
  table: ReportTable(
    headers: const [
      'Klijent',
      'Korisničko ime',
      'Nalog',
      'Završeni treninzi',
      'Unosi u dnevnik',
      'Planovi u periodu',
    ],
    rows: [
      for (final row in report.rows)
        [
          row.clientName,
          row.username,
          row.isActive ? 'Aktivan' : 'Deaktiviran',
          '${row.completedWorkouts}',
          '${row.healthLogs}',
          '${row.plansInPeriod}',
        ],
    ],
    columnWidths: const [2.4, 2, 1.5, 1.3, 1.3, 1.3],
    numericColumns: const {3, 4, 5},
  ),
  totals: [
    'Ukupno klijenata: ${report.rows.length}',
    'Ukupno završenih treninga: ${report.totalCompletedWorkouts}',
    'Ukupno unosa u dnevnik: ${report.totalHealthLogs}',
    'Ukupno planova u periodu: ${report.totalPlansInPeriod}',
  ],
);
