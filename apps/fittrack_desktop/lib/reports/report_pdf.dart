import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;

/// The one table of a report.
class ReportTable {
  const ReportTable({
    required this.headers,
    required this.rows,
    required this.columnWidths,
    required this.numericColumns,
  });

  final List<String> headers;
  final List<List<String>> rows;

  /// The relative width of each column.
  final List<double> columnWidths;

  /// Columns that are aligned to the right.
  final Set<int> numericColumns;
}

/// A4 layout shared by the reports: title, parameters, table, totals and a
/// footer with page numbers.
abstract final class ReportPdf {
  static const emptyMessage = 'Nema podataka za odabrane parametre.';
  static const utcNote = 'Datumi i mjeseci računaju se po UTC vremenu.';

  static const _fontPath = 'packages/fittrack_shared/assets/fonts/poppins';

  /// [parameters] are lines such as `Trener: Svi treneri`.
  static Future<pw.Document> build({
    required String title,
    required List<String> parameters,
    required DateTime generatedAt,
    required ReportTable table,
    required List<String> totals,
  }) async {
    final (regular, bold) = await (
      _font('Poppins-Regular.ttf'),
      _font('Poppins-SemiBold.ttf'),
    ).wait;
    final accent = PdfColor.fromInt(
      AppTheme.light().colorScheme.primary.toARGB32(),
    );
    final utc = generatedAt.toUtc();
    final time =
        '${formatDate(utc)} ${utc.hour.toString().padLeft(2, '0')}:'
        '${utc.minute.toString().padLeft(2, '0')} UTC';

    final document = pw.Document(
      title: title,
      theme: pw.ThemeData.withFont(base: regular, bold: bold),
    );
    document.addPage(
      pw.MultiPage(
        pageFormat: PdfPageFormat.a4,
        // The default of 20 pages is too low; a page holds more than one row.
        maxPages: ReportValidators.maxRows,
        footer: (context) => pw.Padding(
          padding: const pw.EdgeInsets.only(top: 8),
          child: pw.Row(
            mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
            children: [
              pw.Text(utcNote, style: const pw.TextStyle(fontSize: 8)),
              pw.Text(
                'Stranica ${context.pageNumber} od ${context.pagesCount}',
                style: const pw.TextStyle(fontSize: 8),
              ),
            ],
          ),
        ),
        build: (context) => [
          pw.Text(
            title,
            style: pw.TextStyle(font: bold, fontSize: 18, color: accent),
          ),
          pw.SizedBox(height: 8),
          for (final line in [...parameters, 'Generisano: $time'])
            pw.Text(line, style: const pw.TextStyle(fontSize: 10)),
          pw.SizedBox(height: 16),
          if (table.rows.isEmpty)
            pw.Text(emptyMessage)
          else ...[
            _table(table, bold, accent),
            pw.SizedBox(height: 12),
            for (final total in totals)
              pw.Text(total, style: pw.TextStyle(font: bold, fontSize: 10)),
          ],
        ],
      ),
    );
    return document;
  }

  static pw.Widget _table(ReportTable table, pw.Font bold, PdfColor accent) {
    final alignments = {
      for (var i = 0; i < table.headers.length; i++)
        i: table.numericColumns.contains(i)
            ? pw.Alignment.centerRight
            : pw.Alignment.centerLeft,
    };
    return pw.TableHelper.fromTextArray(
      headers: table.headers,
      data: table.rows,
      columnWidths: {
        for (final (index, width) in table.columnWidths.indexed)
          index: pw.FlexColumnWidth(width),
      },
      cellStyle: const pw.TextStyle(fontSize: 9),
      headerStyle: pw.TextStyle(
        font: bold,
        fontSize: 9,
        color: PdfColors.white,
      ),
      headerDecoration: pw.BoxDecoration(color: accent),
      cellAlignments: alignments,
      headerAlignments: alignments,
    );
  }

  static Future<pw.Font> _font(String name) async =>
      pw.Font.ttf(await rootBundle.load('$_fontPath/$name'));
}
