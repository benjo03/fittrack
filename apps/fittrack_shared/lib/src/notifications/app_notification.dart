import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// Notification kinds, equal to the ones the API puts into responses.
abstract final class NotificationTypes {
  static const planPurchased = 'PlanPurchased';
  static const paymentCompleted = 'PaymentCompleted';
  static const planConfirmed = 'PlanConfirmed';
  static const planRejected = 'PlanRejected';
  static const planCancelled = 'PlanCancelled';
  static const paymentRefunded = 'PaymentRefunded';
  static const trainerVerificationResult = 'TrainerVerificationResult';
  static const newMessage = 'NewMessage';
  static const personalRecord = 'PersonalRecord';
  static const trainerAwaitsVerification = 'TrainerAwaitsVerification';

  static const all = [
    planPurchased,
    paymentCompleted,
    planConfirmed,
    planRejected,
    planCancelled,
    paymentRefunded,
    trainerVerificationResult,
    newMessage,
    personalRecord,
    trainerAwaitsVerification,
  ];
}

/// One notification. [id] is only for calls; screens never show it.
class AppNotification {
  const AppNotification({
    required this.id,
    required this.type,
    required this.title,
    required this.body,
    required this.isRead,
    required this.createdAt,
    this.readAt,
    this.targetId,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory AppNotification.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'type': final String type,
      'title': final String title,
      'body': final String body,
      'isRead': final bool isRead,
      'createdAt': final String createdAt,
    } =>
      AppNotification(
        id: id,
        type: type,
        title: title,
        body: body,
        isRead: isRead,
        createdAt: parseServerTime(createdAt),
        readAt: json['readAt'] is String
            ? parseServerTime(json['readAt'] as String)
            : null,
        targetId: json['targetId'] is int ? json['targetId'] as int : null,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final int id;
  final String type;
  final String title;
  final String body;
  final bool isRead;
  final DateTime createdAt;
  final DateTime? readAt;

  /// The ClientPlan or TrainerVerification the notification is about, for
  /// opening it. Never shown.
  final int? targetId;

  AppNotification asRead() => AppNotification(
    id: id,
    type: type,
    title: title,
    body: body,
    isRead: true,
    createdAt: createdAt,
    readAt: readAt ?? DateTime.now().toUtc(),
    targetId: targetId,
  );
}
