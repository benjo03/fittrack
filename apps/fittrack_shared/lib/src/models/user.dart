import '../api/api_exception.dart';

/// The parts of the API's `UserResponse` that the applications use.
class User {
  const User({
    required this.username,
    required this.firstName,
    required this.lastName,
    required this.role,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory User.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'username': final String username,
      'firstName': final String firstName,
      'lastName': final String lastName,
      'role': final String role,
    } =>
      User(
        username: username,
        firstName: firstName,
        lastName: lastName,
        role: role,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String username;
  final String firstName;
  final String lastName;
  final String role;

  String get fullName => '$firstName $lastName';
}
