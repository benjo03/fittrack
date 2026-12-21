import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// One chat message. [content] is plain text. [senderRole] is `Client` or
/// `Trainer`; it tells which messages are the signed in user's own.
class ChatMessage {
  const ChatMessage({
    required this.id,
    required this.clientPlanId,
    required this.senderRole,
    required this.senderName,
    required this.content,
    required this.sentAt,
    this.readAt,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory ChatMessage.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'id': final int id,
      'clientPlanId': final int clientPlanId,
      'senderRole': final String senderRole,
      'senderName': final String senderName,
      'content': final String content,
      'sentAt': final String sentAt,
    } =>
      ChatMessage(
        id: id,
        clientPlanId: clientPlanId,
        senderRole: senderRole,
        senderName: senderName,
        content: content,
        sentAt: parseServerTime(sentAt),
        readAt: json['readAt'] is String
            ? parseServerTime(json['readAt'] as String)
            : null,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// For calls only, never shown.
  final int id;
  final int clientPlanId;
  final String senderRole;
  final String senderName;
  final String content;
  final DateTime sentAt;
  final DateTime? readAt;

  bool isMine(String role) => senderRole == role;

  /// The same message, read at [at].
  ChatMessage asRead(DateTime at) => ChatMessage(
    id: id,
    clientPlanId: clientPlanId,
    senderRole: senderRole,
    senderName: senderName,
    content: content,
    sentAt: sentAt,
    readAt: at,
  );
}

/// One conversation, the chat of a purchased plan. [clientPlanId] is for calls
/// only. [lastMessage] is only the start of the last text.
class Conversation {
  const Conversation({
    required this.clientPlanId,
    required this.planName,
    required this.otherPartyName,
    required this.canSend,
    required this.unreadCount,
    this.lastMessage,
    this.lastMessageAt,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory Conversation.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'clientPlanId': final int clientPlanId,
      'planName': final String planName,
      'otherPartyName': final String otherPartyName,
      'canSend': final bool canSend,
      'unreadCount': final int unreadCount,
    } =>
      Conversation(
        clientPlanId: clientPlanId,
        planName: planName,
        otherPartyName: otherPartyName,
        canSend: canSend,
        unreadCount: unreadCount,
        lastMessage: json['lastMessage'] is String
            ? json['lastMessage'] as String
            : null,
        lastMessageAt: json['lastMessageAt'] is String
            ? parseServerTime(json['lastMessageAt'] as String)
            : null,
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final int clientPlanId;
  final String planName;
  final String otherPartyName;

  /// False once the plan is no longer confirmed; the history stays readable.
  final bool canSend;
  final int unreadCount;
  final String? lastMessage;
  final DateTime? lastMessageAt;
}

/// The other side read the conversation: every message of the side that sent
/// it (not [readerRole]) up to [upTo] is read at [readAt]. It carries no text.
class MessagesRead {
  const MessagesRead({
    required this.clientPlanId,
    required this.readerRole,
    required this.readAt,
    required this.upTo,
  });

  /// Throws [ApiException] when the push does not have the expected fields.
  factory MessagesRead.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'clientPlanId': final int clientPlanId,
      'readerRole': final String readerRole,
      'readAt': final String readAt,
      'upTo': final String upTo,
    } =>
      MessagesRead(
        clientPlanId: clientPlanId,
        readerRole: readerRole,
        readAt: parseServerTime(readAt),
        upTo: parseServerTime(upTo),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final int clientPlanId;
  final String readerRole;
  final DateTime readAt;
  final DateTime upTo;
}
