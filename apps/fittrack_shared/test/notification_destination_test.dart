import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

AppNotification notification(String type, {int? targetId = 7}) =>
    AppNotification(
      id: 1,
      type: type,
      title: 'Naslov',
      body: 'Tekst',
      isRead: false,
      createdAt: DateTime.utc(2026, 12, 20),
      targetId: targetId,
    );

void main() {
  group('NotificationDestinations.resolve', () {
    test('the admin opens the verification request', () {
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.trainerAwaitsVerification),
          AppRoles.admin,
        ),
        const NotificationDestination(NotificationScreen.adminVerification, 7),
      );
    });

    test('a trainer opens the request for a purchase and a cancellation', () {
      for (final type in [
        NotificationTypes.planPurchased,
        NotificationTypes.planCancelled,
      ]) {
        expect(
          NotificationDestinations.resolve(
            notification(type),
            AppRoles.trainer,
          ),
          const NotificationDestination(NotificationScreen.trainerRequest, 7),
          reason: type,
        );
      }
    });

    test('the verification result opens the trainer home without a target', () {
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.trainerVerificationResult),
          AppRoles.trainer,
        ),
        const NotificationDestination(NotificationScreen.trainerHome),
      );
    });

    test('a client opens the plan for every purchase event', () {
      for (final type in [
        NotificationTypes.paymentCompleted,
        NotificationTypes.planConfirmed,
        NotificationTypes.planRejected,
        NotificationTypes.planCancelled,
        NotificationTypes.paymentRefunded,
      ]) {
        expect(
          NotificationDestinations.resolve(notification(type), AppRoles.client),
          const NotificationDestination(NotificationScreen.clientPlan, 7),
          reason: type,
        );
      }
    });

    test('a new message opens the chat for a trainer and a client', () {
      for (final role in [AppRoles.trainer, AppRoles.client]) {
        expect(
          NotificationDestinations.resolve(
            notification(NotificationTypes.newMessage),
            role,
          ),
          const NotificationDestination(NotificationScreen.chat, 7),
          reason: role,
        );
      }
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.newMessage),
          AppRoles.admin,
        ),
        isNull,
      );
    });

    test('a notification stored without a target opens the screen only', () {
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.planConfirmed, targetId: null),
          AppRoles.client,
        ),
        const NotificationDestination(NotificationScreen.clientPlan),
      );
    });

    test('a type that has no screen for the role opens nothing', () {
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.planPurchased),
          AppRoles.client,
        ),
        isNull,
      );
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.personalRecord),
          AppRoles.trainer,
        ),
        isNull,
      );
    });

    test('a personal record opens the workout of the client', () {
      expect(
        NotificationDestinations.resolve(
          notification(NotificationTypes.personalRecord),
          AppRoles.client,
        ),
        const NotificationDestination(NotificationScreen.workoutDetails, 7),
      );
    });
  });

  group('NotificationDestinations.isMissingTarget', () {
    test('404 and 403 mean the item is gone or not the user\'s', () {
      expect(
        NotificationDestinations.isMissingTarget(
          const ApiException('x', statusCode: 404),
        ),
        isTrue,
      );
      expect(
        NotificationDestinations.isMissingTarget(
          const ApiException('x', statusCode: 403),
        ),
        isTrue,
      );
      expect(
        NotificationDestinations.isMissingTarget(
          const ApiException('x', statusCode: 500),
        ),
        isFalse,
      );
    });
  });
}
