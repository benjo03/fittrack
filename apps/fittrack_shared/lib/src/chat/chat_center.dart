import 'dart:async';

import 'package:flutter/foundation.dart';

import '../api/api_exception.dart';
import '../notifications/notification_center.dart';
import 'chat_service.dart';

/// The number of unread messages behind the message icon. A new message always
/// comes with a notification, so the count is read again whenever the
/// notification center changes; [revision] tells the conversation list to read
/// again.
class ChatCenter extends ChangeNotifier {
  ChatCenter({required this.service, required this._notifications});

  final ChatService service;
  final NotificationCenter _notifications;

  int _unreadCount = 0;
  int _revision = 0;
  int _seenNotificationRevision = 0;
  bool _isDisposed = false;

  int get unreadCount => _unreadCount;

  int get revision => _revision;

  Future<void> start() async {
    _seenNotificationRevision = _notifications.revision;
    _notifications.addListener(_onNotificationsChanged);
    await refresh();
  }

  /// Reads the count from the server. A failed read keeps the old count.
  Future<void> refresh() async {
    try {
      final count = await service.unreadCount();
      if (_isDisposed) {
        return;
      }
      _unreadCount = count;
      _revision++;
      notifyListeners();
    } on ApiException catch (error) {
      debugPrint('Reading the unread messages failed: ${error.message}');
    } on FormatException {
      debugPrint('Reading the unread messages failed: unexpected answer');
    }
  }

  void _onNotificationsChanged() {
    if (_notifications.revision != _seenNotificationRevision) {
      _seenNotificationRevision = _notifications.revision;
      unawaited(refresh());
    }
  }

  @override
  void dispose() {
    _isDisposed = true;
    _notifications.removeListener(_onNotificationsChanged);
    super.dispose();
  }
}
