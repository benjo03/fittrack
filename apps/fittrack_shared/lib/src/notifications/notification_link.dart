import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:signalr_netcore/iretry_policy.dart';
import 'package:signalr_netcore/signalr_client.dart';

import 'app_notification.dart';

/// The live connection to the server. Implemented with SignalR, and replaced by
/// a fake in tests.
abstract class NotificationLink {
  /// Every notification the server pushes to the signed in user.
  Stream<AppNotification> get received;

  /// Fires when a lost connection is back, so missed notifications can be read.
  Stream<void> get reconnected;

  /// Connects and keeps trying until [stop]. Never throws.
  Future<void> start();

  Future<void> stop();
}

/// Retries without end, at most every 30 seconds, so a phone that was offline
/// for an hour is connected again as soon as the network is back.
class _KeepTryingPolicy implements IRetryPolicy {
  static const delays = [0, 2000, 10000, 30000];

  @override
  int? nextRetryDelayInMilliseconds(RetryContext retryContext) =>
      delays[retryContext.previousRetryCount.clamp(0, delays.length - 1)];
}

class SignalRNotificationLink implements NotificationLink {
  SignalRNotificationLink({
    required String baseUrl,
    required this._token,
    this.startRetryDelay = const Duration(seconds: 10),
  }) : _url = '$baseUrl/hubs/notifications';

  static const receivedMethod = 'NotificationReceived';

  final String _url;
  final String? Function() _token;
  final Duration startRetryDelay;

  final _received = StreamController<AppNotification>.broadcast();
  final _reconnected = StreamController<void>.broadcast();
  HubConnection? _connection;
  Timer? _retryTimer;
  bool _stopped = true;

  @override
  Stream<AppNotification> get received => _received.stream;

  @override
  Stream<void> get reconnected => _reconnected.stream;

  @override
  Future<void> start() async {
    _stopped = false;
    final connection = HubConnectionBuilder()
        .withUrl(
          _url,
          options: HttpConnectionOptions(
            // Read again on every (re)connect, so a new login is picked up.
            accessTokenFactory: () async => _token() ?? '',
          ),
        )
        .withAutomaticReconnect(reconnectPolicy: _KeepTryingPolicy())
        .build();
    connection.on(receivedMethod, _onReceived);
    connection.onreconnected(({connectionId}) => _reconnected.add(null));
    connection.onclose(({error}) => _scheduleStart());
    _connection = connection;
    await _connect(connection);
  }

  @override
  Future<void> stop() async {
    _stopped = true;
    _retryTimer?.cancel();
    final connection = _connection;
    _connection = null;
    try {
      await connection?.stop();
    } on Object catch (error) {
      // The connection is gone either way; only the kind of failure is logged.
      debugPrint('Closing the notification connection failed: ${error.runtimeType}');
    }
  }

  void _onReceived(List<Object?>? arguments) {
    final payload = arguments?.firstOrNull;
    if (payload is! Map<String, dynamic>) {
      return;
    }
    try {
      _received.add(AppNotification.fromJson(payload));
    } on Object catch (error) {
      // A malformed push is skipped; the list still has the stored one.
      debugPrint('A notification push was skipped: ${error.runtimeType}');
    }
  }

  Future<void> _connect(HubConnection connection) async {
    try {
      await connection.start();
      // What arrived while the connection was down is read from the server.
      _reconnected.add(null);
    } on Object catch (error) {
      debugPrint('The notification connection failed: ${error.runtimeType}');
      _scheduleStart();
    }
  }

  void _scheduleStart() {
    final connection = _connection;
    if (_stopped || connection == null) {
      return;
    }
    _retryTimer?.cancel();
    _retryTimer = Timer(startRetryDelay, () {
      if (!_stopped && identical(connection, _connection)) {
        _connect(connection);
      }
    });
  }
}
