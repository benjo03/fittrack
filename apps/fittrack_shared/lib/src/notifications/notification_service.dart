import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'app_notification.dart';

/// The calls for the signed in user's notifications.
class NotificationService {
  NotificationService(this._client);

  static const path = '/notifications';

  final ApiClient _client;

  Future<PagedResult<AppNotification>> list({
    required int page,
    required int pageSize,
  }) async {
    final json = await _client.getObject('$path?page=$page&pageSize=$pageSize');
    return PagedResult.fromJson(json, AppNotification.fromJson);
  }

  Future<int> unreadCount() async {
    final json = await _client.getObject('$path/unread-count');
    final count = json['count'];
    if (count is! int) {
      throw const FormatException('The unread count is missing.');
    }
    return count;
  }

  Future<void> markRead(int id) => _client.post('$path/$id/read');

  Future<void> markAllRead() => _client.post('$path/read-all');
}
