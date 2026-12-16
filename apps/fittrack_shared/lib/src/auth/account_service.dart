import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../models/auth_response.dart';
import '../models/registration.dart';

/// The calls a visitor makes without being signed in.
class AccountService {
  const AccountService(this._client);

  final ApiClient _client;

  Future<AuthResponse> registerClient(Registration registration) =>
      _register('/auth/register/client', registration.toJson());

  Future<AuthResponse> registerTrainer(
    Registration registration, {
    required String bio,
  }) => _register('/auth/register/trainer', {
    ...registration.toJson(),
    'bio': bio,
  });

  /// Returns the server's answer, which is the same for every address.
  Future<String> requestPasswordCode(String email) async {
    final response = await _client.postObject('/auth/forgot-password', {
      'email': email,
    });
    return switch (response) {
      {'message': final String message} => message,
      _ => throw const ApiException(ApiException.genericMessage),
    };
  }

  Future<void> resetPassword({
    required String email,
    required String code,
    required String newPassword,
    required String confirmPassword,
  }) => _client.post('/auth/reset-password', {
    'email': email,
    'code': code,
    'newPassword': newPassword,
    'confirmPassword': confirmPassword,
  });

  Future<AuthResponse> _register(
    String path,
    Map<String, dynamic> body,
  ) async => AuthResponse.fromJson(await _client.postObject(path, body));
}
