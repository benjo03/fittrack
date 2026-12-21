import 'dart:typed_data';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../api/image_bytes_cache.dart';
import '../exercises/image_formats.dart';
import '../formatting/date_format.dart';
import '../models/auth_response.dart';
import '../models/user.dart';

/// The calls for the signed in user's own profile, photo and password.
class ProfileService {
  ProfileService(this._client)
    : _imageCache = ImageBytesCache(_client, maxEntries: maxCachedImages);

  static const path = '/users/me';
  static const imageField = 'file';
  static const maxCachedImages = 10;

  final ApiClient _client;
  final ImageBytesCache _imageCache;

  /// Sends the whole profile. An empty optional value clears it on the server.
  Future<User> update({
    required String firstName,
    required String lastName,
    required String email,
    String? phoneNumber,
    String? gender,
    DateTime? dateOfBirth,
    int? heightCm,
    String? bio,
  }) async => User.fromJson(
    await _client.putObject(path, {
      'firstName': firstName,
      'lastName': lastName,
      'email': email,
      'phoneNumber': phoneNumber,
      'gender': gender,
      'dateOfBirth': dateOfBirth == null ? null : formatApiDate(dateOfBirth),
      'heightCm': heightCm,
      'bio': bio,
    }),
  );

  /// Replaces the photo. The extension decides the content type.
  Future<User> uploadPhoto({
    required String fileName,
    required List<int> bytes,
  }) async {
    final contentType = ImageFormats.contentTypeOf(fileName);
    if (contentType == null) {
      throw const ApiException(ImageFormats.unsupportedMessage);
    }
    return User.fromJson(
      await _client.postFile(
        '$path/image',
        field: imageField,
        fileName: fileName,
        contentType: contentType,
        bytes: bytes,
      ),
    );
  }

  /// The server ends the sessions that hold the old password and answers with
  /// a new token for this one.
  Future<AuthResponse> changePassword({
    required String currentPassword,
    required String newPassword,
    required String confirmPassword,
  }) async => AuthResponse.fromJson(
    await _client.putObject('$path/password', {
      'currentPassword': currentPassword,
      'newPassword': newPassword,
      'confirmPassword': confirmPassword,
    }),
  );

  Future<Uint8List> imageBytes(String imageUrl) => _imageCache.bytes(imageUrl);
}
