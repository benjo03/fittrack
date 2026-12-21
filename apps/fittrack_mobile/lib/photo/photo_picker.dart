import 'package:image_picker/image_picker.dart';

/// A photo chosen from the gallery, read into memory.
class PickedPhoto {
  const PickedPhoto({required this.fileName, required this.bytes});

  final String fileName;
  final List<int> bytes;
}

/// Lets the user choose a photo; null when they close the gallery.
typedef PhotoPicker = Future<PickedPhoto?> Function();

/// The gallery only: no camera, so the app asks for no camera permission. The
/// photo is scaled down on the device, so it stays well below the upload limit.
Future<PickedPhoto?> pickPhotoFromGallery() async {
  final file = await ImagePicker().pickImage(
    source: ImageSource.gallery,
    maxWidth: 1024,
    maxHeight: 1024,
    imageQuality: 85,
  );
  if (file == null) {
    return null;
  }
  return PickedPhoto(fileName: file.name, bytes: await file.readAsBytes());
}
