import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'chat_models.dart';

/// The calls for the chat of the signed in trainer or client.
class ChatService {
  ChatService(this._client);

  static const path = '/chat';

  final ApiClient _client;

  Future<PagedResult<Conversation>> conversations({
    required int page,
    required int pageSize,
  }) async => PagedResult.fromJson(
    await _client.getObject(
      '$path/conversations?page=$page&pageSize=$pageSize',
    ),
    Conversation.fromJson,
  );

  Future<Conversation> conversation(int clientPlanId) async =>
      Conversation.fromJson(
        await _client.getObject('$path/conversations/$clientPlanId'),
      );

  /// Newest first.
  Future<PagedResult<ChatMessage>> messages(
    int clientPlanId, {
    required int page,
    required int pageSize,
  }) async => PagedResult.fromJson(
    await _client.getObject(
      '$path/conversations/$clientPlanId/messages'
      '?page=$page&pageSize=$pageSize',
    ),
    ChatMessage.fromJson,
  );

  Future<ChatMessage> send(int clientPlanId, String content) async =>
      ChatMessage.fromJson(
        await _client.postObject('$path/conversations/$clientPlanId/messages', {
          'content': content,
        }),
      );

  Future<void> markRead(int clientPlanId) =>
      _client.post('$path/conversations/$clientPlanId/read');

  Future<int> unreadCount() async {
    final json = await _client.getObject('$path/unread-count');
    final count = json['count'];
    if (count is! int) {
      throw const FormatException('The unread count is missing.');
    }
    return count;
  }
}
