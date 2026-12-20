import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// A trainer's request to be verified, as the admin sees it.
class TrainerVerification {
  const TrainerVerification({
    required this.id,
    required this.trainerName,
    required this.username,
    required this.email,
    required this.status,
    required this.submittedAt,
    this.bio,
    this.reviewedByName,
    this.reviewedAt,
    this.rejectionReason,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory TrainerVerification.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'id': final int id,
          'trainerName': final String trainerName,
          'username': final String username,
          'email': final String email,
          'status': final String status,
          'submittedAt': final String submittedAt,
        } =>
          TrainerVerification(
            id: id,
            trainerName: trainerName,
            username: username,
            email: email,
            status: status,
            submittedAt: parseServerTime(submittedAt),
            bio: _text(json['bio']),
            reviewedByName: _text(json['reviewedByName']),
            reviewedAt: _time(json['reviewedAt']),
            rejectionReason: _text(json['rejectionReason']),
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  /// Only for calls; the screens never show it.
  final int id;
  final String trainerName;
  final String username;
  final String email;

  /// One of `TrainerVerificationStatuses`.
  final String status;
  final DateTime submittedAt;
  final String? bio;
  final String? reviewedByName;
  final DateTime? reviewedAt;
  final String? rejectionReason;

  static String? _text(Object? value) => value is String ? value : null;

  static DateTime? _time(Object? value) =>
      value is String ? parseServerTime(value) : null;
}
