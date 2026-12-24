import '../api/api_exception.dart';
import '../constants/app_roles.dart';
import 'app_notification.dart';

/// The screens a notification can open.
enum NotificationScreen {
  /// Admin: "Verifikacija trenera", the request singled out.
  adminVerification,

  /// Trainer: "Zahtjevi", the purchase singled out.
  trainerRequest,

  /// Client: the plan in "Moji planovi".
  clientPlan,

  /// Trainer and client: the chat of a plan.
  chat,

  /// Trainer: the home screen, which shows the verification status.
  trainerHome,

  /// Client: the finished workout in which the records were set.
  workoutDetails,
}

/// Where a notification leads. [targetId] is only for calls, never shown. It
/// is null for a notification that was stored without a target.
class NotificationDestination {
  const NotificationDestination(this.screen, [this.targetId]);

  final NotificationScreen screen;
  final int? targetId;

  @override
  bool operator ==(Object other) =>
      other is NotificationDestination &&
      other.screen == screen &&
      other.targetId == targetId;

  @override
  int get hashCode => Object.hash(screen, targetId);
}

/// One mapping from notification type and role to a destination, used by the
/// admin and the mobile app alike.
abstract final class NotificationDestinations {
  static const missingTargetMessage =
      'Stavka na koju se obavijest odnosi više ne postoji ili nije dostupna.';

  /// Null when the notification opens nothing (for example a type that has no
  /// screen for the role).
  static NotificationDestination? resolve(
    AppNotification notification,
    String role,
  ) {
    final target = notification.targetId;
    return switch ((notification.type, role)) {
      (NotificationTypes.trainerAwaitsVerification, AppRoles.admin) =>
        NotificationDestination(NotificationScreen.adminVerification, target),
      (NotificationTypes.planPurchased, AppRoles.trainer) ||
      (
        NotificationTypes.planCancelled,
        AppRoles.trainer,
      ) => NotificationDestination(NotificationScreen.trainerRequest, target),
      (NotificationTypes.newMessage, AppRoles.trainer) ||
      (
        NotificationTypes.newMessage,
        AppRoles.client,
      ) => NotificationDestination(NotificationScreen.chat, target),
      (NotificationTypes.personalRecord, AppRoles.client) =>
        NotificationDestination(NotificationScreen.workoutDetails, target),
      (NotificationTypes.trainerVerificationResult, AppRoles.trainer) =>
        const NotificationDestination(NotificationScreen.trainerHome),
      (NotificationTypes.paymentCompleted, AppRoles.client) ||
      (NotificationTypes.planConfirmed, AppRoles.client) ||
      (NotificationTypes.planRejected, AppRoles.client) ||
      (NotificationTypes.planCancelled, AppRoles.client) ||
      (
        NotificationTypes.paymentRefunded,
        AppRoles.client,
      ) => NotificationDestination(NotificationScreen.clientPlan, target),
      _ => null,
    };
  }

  /// True when the server says the item does not exist or is not the user's.
  static bool isMissingTarget(ApiException error) =>
      error.statusCode == 404 || error.statusCode == 403;
}
