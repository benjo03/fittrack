/// The image formats the API accepts, chosen by file extension.
abstract final class ImageFormats {
  static const extensions = ['png', 'jpg', 'jpeg', 'webp'];

  static const _contentTypes = {
    'png': 'image/png',
    'jpg': 'image/jpeg',
    'jpeg': 'image/jpeg',
    'webp': 'image/webp',
  };

  static const unsupportedMessage = 'Slika mora biti PNG, JPEG ili WebP.';

  /// The content type for a file name, or null when the extension is not allowed.
  static String? contentTypeOf(String fileName) {
    final dot = fileName.lastIndexOf('.');
    if (dot < 0) {
      return null;
    }
    return _contentTypes[fileName.substring(dot + 1).toLowerCase()];
  }
}
