import '../api/api_exception.dart';

/// The parts of the API's `UserResponse` that the applications use.
class User {
  const User({
    required this.username,
    required this.email,
    required this.firstName,
    required this.lastName,
    required this.role,
    this.phoneNumber,
    this.bio,
    this.trainerVerificationStatus,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory User.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'username': final String username,
      'email': final String email,
      'firstName': final String firstName,
      'lastName': final String lastName,
      'role': final String role,
    } =>
      User(
        username: username,
        email: email,
        firstName: firstName,
        lastName: lastName,
        role: role,
        phoneNumber: _optional(json['phoneNumber']),
        bio: _optional(json['bio']),
        trainerVerificationStatus: _optional(json['trainerVerificationStatus']),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String username;
  final String email;
  final String firstName;
  final String lastName;
  final String role;
  final String? phoneNumber;
  final String? bio;

  /// Set for trainers only, one of `TrainerVerificationStatuses`.
  final String? trainerVerificationStatus;

  String get fullName => '$firstName $lastName';

  static String? _optional(Object? value) => value is String ? value : null;
}
