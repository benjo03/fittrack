import 'dart:async';

import 'package:flutter/foundation.dart';

import '../api/api_exception.dart';
import 'app_notification.dart';
import 'notification_link.dart';
import 'notification_service.dart';

/// The unread count behind the bell, kept live. [revision] changes whenever the
/// list on screen should be read again.
class NotificationCenter extends ChangeNotifier {
  NotificationCenter({required this.service, required this._link});

  final NotificationService service;
  final NotificationLink _link;

  final _subscriptions = <StreamSubscription<void>>[];
  int _unreadCount = 0;
  int _revision = 0;
  bool _isStarted = false;
  bool _isDisposed = false;

  int get unreadCount => _unreadCount;

  int get revision => _revision;

  /// Connects and reads the count. A failed read keeps the old count; the
  /// next push or reconnect reads it again.
  Future<void> start() async {
    if (_isStarted) {
      return;
    }
    _isStarted = true;
    _subscriptions
      ..add(_link.received.listen(_onReceived))
      ..add(_link.reconnected.listen((_) => refresh()));
    await Future.wait([refresh(), _link.start()]);
  }

  Future<void> stop() async {
    _isStarted = false;
    for (final subscription in _subscriptions) {
      await subscription.cancel();
    }
    _subscriptions.clear();
    await _link.stop();
  }

  /// Reads the count from the server and tells the list to read again.
  Future<void> refresh() async {
    try {
      final count = await service.unreadCount();
      _set(count, listChanged: true);
    } on ApiException catch (error) {
      debugPrint('Reading the unread count failed: ${error.message}');
    } on FormatException {
      debugPrint('Reading the unread count failed: unexpected answer');
    }
  }

  /// Throws [ApiException].
  Future<void> markRead(AppNotification notification) async {
    if (notification.isRead) {
      return;
    }
    await service.markRead(notification.id);
    await _readCountAfterChange();
  }

  /// Throws [ApiException].
  Future<void> markAllRead() async {
    await service.markAllRead();
    await _readCountAfterChange();
  }

  Future<void> _readCountAfterChange() async {
    try {
      _set(await service.unreadCount(), listChanged: false);
    } on ApiException {
      _set(_unreadCount, listChanged: false);
    }
  }

  void _onReceived(AppNotification notification) {
    _set(_unreadCount + (notification.isRead ? 0 : 1), listChanged: true);
  }

  void _set(int count, {required bool listChanged}) {
    if (_isDisposed) {
      return;
    }
    _unreadCount = count;
    if (listChanged) {
      _revision++;
    }
    notifyListeners();
  }

  @override
  void dispose() {
    _isDisposed = true;
    for (final subscription in _subscriptions) {
      unawaited(subscription.cancel());
    }
    _subscriptions.clear();
    unawaited(_link.stop());
    super.dispose();
  }
}
