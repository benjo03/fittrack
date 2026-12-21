import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:fittrack_shared/fittrack_shared.dart';

/// An image chosen on this computer, read into memory for upload.
class PickedImage {
  const PickedImage({required this.name, required this.bytes});

  final String name;
  final Uint8List bytes;
}

/// Opens the file dialog. Returns null when the dialog is cancelled.
typedef ImagePicker = Future<PickedImage?> Function();

/// A guard against reading a huge file into memory. The real limit is the
/// server's, which answers with its own message.
const _readLimitBytes = 25 * 1024 * 1024;

const imageTooBigToReadMessage = 'Slika je prevelika za učitavanje.';

Future<PickedImage?> pickImageFile() => _pickImage('Odaberite sliku vježbe');

Future<PickedImage?> pickNewsImageFile() =>
    _pickImage('Odaberite sliku vijesti');

Future<PickedImage?> _pickImage(String dialogTitle) async {
  final file = await FilePicker.pickFile(
    dialogTitle: dialogTitle,
    type: FileType.custom,
    allowedExtensions: ImageFormats.extensions,
  );
  if (file == null) {
    return null;
  }
  final length = await file.length();
  if (length != null && length > _readLimitBytes) {
    throw const ApiException(imageTooBigToReadMessage);
  }
  return PickedImage(name: file.name, bytes: await file.readAsBytes());
}
