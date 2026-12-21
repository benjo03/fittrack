import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:signalr_netcore/iretry_policy.dart';
import 'package:signalr_netcore/signalr_client.dart';

import 'chat_models.dart';

/// The live connection of the chat. Implemented with SignalR, and replaced by
/// a fake in tests. Sending goes through [ChatService]; the link only receives.
abstract class ChatLink {
  /// Every message of a joined conversation, also the user's own.
  Stream<ChatMessage> get received;

  /// Fires when the other side read the conversation, so the ticks of the
  /// user's own messages can change without a reload.
  Stream<MessagesRead> get read;

  /// Fires when a lost connection is back, so missed messages can be read.
  Stream<void> get reconnected;

  /// Starts receiving the messages of a conversation. Connects first if needed
  /// and never throws; a conversation that could not be joined is joined again
  /// when the connection is back.
  Future<void> join(int clientPlanId);

  Future<void> leave(int clientPlanId);

  Future<void> stop();
}

class _KeepTryingPolicy implements IRetryPolicy {
  static const delays = [0, 2000, 10000, 30000];

  @override
  int? nextRetryDelayInMilliseconds(RetryContext retryContext) =>
      delays[retryContext.previousRetryCount.clamp(0, delays.length - 1)];
}

class SignalRChatLink implements ChatLink {
  SignalRChatLink({
    required String baseUrl,
    required this._token,
    this.startRetryDelay = const Duration(seconds: 10),
  }) : _url = '$baseUrl/hubs/chat';

  static const receivedMethod = 'MessageReceived';
  static const readMethod = 'MessagesRead';
  static const joinMethod = 'JoinConversation';
  static const leaveMethod = 'LeaveConversation';

  final String _url;
  final String? Function() _token;
  final Duration startRetryDelay;

  final _received = StreamController<ChatMessage>.broadcast();
  final _read = StreamController<MessagesRead>.broadcast();
  final _reconnected = StreamController<void>.broadcast();
  final _joined = <int>{};
  HubConnection? _connection;
  Timer? _retryTimer;
  bool _stopped = true;

  @override
  Stream<ChatMessage> get received => _received.stream;

  @override
  Stream<MessagesRead> get read => _read.stream;

  @override
  Stream<void> get reconnected => _reconnected.stream;

  @override
  Future<void> join(int clientPlanId) async {
    _joined.add(clientPlanId);
    final connection = _connection ?? _build();
    if (connection.state == HubConnectionState.Connected) {
      await _joinOne(connection, clientPlanId);
    } else if (connection.state == HubConnectionState.Disconnected) {
      await _connect(connection);
    }
  }

  @override
  Future<void> leave(int clientPlanId) async {
    _joined.remove(clientPlanId);
    final connection = _connection;
    if (connection == null ||
        connection.state != HubConnectionState.Connected) {
      return;
    }
    try {
      await connection.invoke(leaveMethod, args: [clientPlanId]);
    } on Object catch (error) {
      debugPrint('Leaving a conversation failed: ${error.runtimeType}');
    }
  }

  @override
  Future<void> stop() async {
    _stopped = true;
    _retryTimer?.cancel();
    _joined.clear();
    final connection = _connection;
    _connection = null;
    try {
      await connection?.stop();
    } on Object catch (error) {
      debugPrint('Closing the chat connection failed: ${error.runtimeType}');
    }
  }

  HubConnection _build() {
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
    connection.on(readMethod, _onRead);
    connection.onreconnected(({connectionId}) async {
      await _joinAll(connection);
      _reconnected.add(null);
    });
    connection.onclose(({error}) => _scheduleStart());
    _connection = connection;
    return connection;
  }

  void _onReceived(List<Object?>? arguments) {
    final payload = arguments?.firstOrNull;
    if (payload is! Map<String, dynamic>) {
      return;
    }
    try {
      _received.add(ChatMessage.fromJson(payload));
    } on Object catch (error) {
      // A malformed push is skipped; the history still has the stored one.
      debugPrint('A chat push was skipped: ${error.runtimeType}');
    }
  }

  void _onRead(List<Object?>? arguments) {
    final payload = arguments?.firstOrNull;
    if (payload is! Map<String, dynamic>) {
      return;
    }
    try {
      _read.add(MessagesRead.fromJson(payload));
    } on Object catch (error) {
      // A malformed push is skipped; reloading the history shows the state.
      debugPrint('A read push was skipped: ${error.runtimeType}');
    }
  }

  Future<void> _connect(HubConnection connection) async {
    try {
      await connection.start();
      await _joinAll(connection);
      _reconnected.add(null);
    } on Object catch (error) {
      debugPrint('The chat connection failed: ${error.runtimeType}');
      _scheduleStart();
    }
  }

  Future<void> _joinAll(HubConnection connection) async {
    for (final id in _joined.toList()) {
      await _joinOne(connection, id);
    }
  }

  Future<void> _joinOne(HubConnection connection, int clientPlanId) async {
    try {
      await connection.invoke(joinMethod, args: [clientPlanId]);
    } on Object catch (error) {
      debugPrint('Joining a conversation failed: ${error.runtimeType}');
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
