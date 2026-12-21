import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// The parts of the API's `UserResponse` that the applications use.
class User {
  const User({
    required this.username,
    required this.email,
    required this.firstName,
    required this.lastName,
    required this.role,
    this.phoneNumber,
    this.gender,
    this.dateOfBirth,
    this.heightCm,
    this.bio,
    this.profileImageUrl,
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
        gender: _optional(json['gender']),
        dateOfBirth: switch (_optional(json['dateOfBirth'])) {
          final String value => parseApiDate(value),
          null => null,
        },
        heightCm: json['heightCm'] is int ? json['heightCm'] as int : null,
        bio: _optional(json['bio']),
        profileImageUrl: _optional(json['profileImageUrl']),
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

  /// One of `Genders.all`.
  final String? gender;

  /// A calendar date without a time.
  final DateTime? dateOfBirth;
  final int? heightCm;
  final String? bio;

  /// The address of the user's own photo, which changes with every upload.
  final String? profileImageUrl;

  /// Set for trainers only, one of `TrainerVerificationStatuses`.
  final String? trainerVerificationStatus;

  String get fullName => '$firstName $lastName';

  static String? _optional(Object? value) => value is String ? value : null;
}
