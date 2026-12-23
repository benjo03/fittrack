import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:pdf/pdf.dart';
import 'package:printing/printing.dart';

/// Where a finished PDF goes. Tests replace it, because both ways need Windows.
class ReportOutput {
  const ReportOutput();

  /// Asks for the location with the Windows Save dialog and writes the file
  /// there. False when the dialog was cancelled, and then nothing is written.
  Future<bool> save(Uint8List bytes, String fileName) async {
    final saved = await FilePicker.saveFile(
      fileName: fileName,
      bytes: bytes,
      dialogTitle: 'Sačuvaj izvještaj',
      windowsOptions: const WindowsOptions(saveExtensions: ['pdf']),
    );
    return saved != null;
  }

  /// Opens the print dialog with exactly these bytes.
  Future<void> printDocument(Uint8List bytes, String name) =>
      Printing.layoutPdf(
        onLayout: (_) => bytes,
        name: name,
        format: PdfPageFormat.a4,
        dynamicLayout: false,
      );
}
