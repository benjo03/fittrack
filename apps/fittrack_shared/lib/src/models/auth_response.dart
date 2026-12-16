import '../api/api_exception.dart';
import 'user.dart';

class AuthResponse {
  const AuthResponse({required this.token, required this.user});

  /// Throws [ApiException] when the response does not have the expected fields.
  factory AuthResponse.fromJson(Map<String, dynamic> json) => switch (json) {
    {'token': final String token, 'user': final Map<String, dynamic> user} =>
      AuthResponse(token: token, user: User.fromJson(user)),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String token;
  final User user;
}
