import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// A user as the admin sees them in the list and the edit form.
class AdminUser {
  const AdminUser({
    required this.id,
    required this.username,
    required this.firstName,
    required this.lastName,
    required this.email,
    required this.role,
    required this.isActive,
    required this.createdAt,
    this.phoneNumber,
    this.bio,
    this.trainerVerificationStatus,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory AdminUser.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'username': final String username,
      'firstName': final String firstName,
      'lastName': final String lastName,
      'email': final String email,
      'role': final String role,
      'isActive': final bool isActive,
      'createdAt': final String createdAt,
    } =>
      AdminUser(
        id: id,
        username: username,
        firstName: firstName,
        lastName: lastName,
        email: email,
        role: role,
        isActive: isActive,
        createdAt: parseServerTime(createdAt),
        phoneNumber: _text(json['phoneNumber']),
        bio: _text(json['bio']),
        trainerVerificationStatus: _text(json['trainerVerificationStatus']),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// Only for calls; the screens never show it.
  final int id;
  final String username;
  final String firstName;
  final String lastName;
  final String email;
  final String? phoneNumber;
  final String? bio;

  /// One of `AppRoles`.
  final String role;
  final bool isActive;
  final DateTime createdAt;

  /// Set for trainers only, one of `TrainerVerificationStatuses`.
  final String? trainerVerificationStatus;

  String get fullName => '$firstName $lastName';

  static String? _text(Object? value) => value is String ? value : null;
}
