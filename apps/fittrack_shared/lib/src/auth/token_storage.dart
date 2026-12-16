import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// The protected storage could not be read, written or cleared.
class TokenStorageException implements Exception {
  const TokenStorageException(this.cause);

  final Exception cause;
}

/// Implementations throw [TokenStorageException] when the storage fails.
abstract interface class TokenStorage {
  Future<String?> read();

  Future<void> write(String token);

  Future<void> clear();
}

/// Keeps the token in the storage protected by the operating system.
class SecureTokenStorage implements TokenStorage {
  const SecureTokenStorage([this._storage = const FlutterSecureStorage()]);

  static const _key = 'fittrack_token';

  final FlutterSecureStorage _storage;

  @override
  Future<String?> read() => _guard(() => _storage.read(key: _key));

  @override
  Future<void> write(String token) =>
      _guard(() => _storage.write(key: _key, value: token));

  @override
  Future<void> clear() => _guard(() => _storage.delete(key: _key));

  // Each platform fails with its own type: on Windows the plugin throws
  // WindowsException, FormatException or FileSystemException.
  Future<T> _guard<T>(Future<T> Function() action) async {
    try {
      return await action();
    } on Exception catch (error) {
      throw TokenStorageException(error);
    }
  }
}
