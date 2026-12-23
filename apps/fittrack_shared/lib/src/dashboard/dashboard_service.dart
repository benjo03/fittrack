import '../api/api_client.dart';
import 'dashboard.dart';

/// The totals and charts of the admin.
class DashboardService {
  const DashboardService(this._client);

  static const path = '/dashboard';

  /// The periods the server accepts, in months.
  static const periods = [6, 12, 24];
  static const defaultPeriod = 12;

  final ApiClient _client;

  /// [refresh] skips the answer the server keeps for a short time.
  Future<Dashboard> load({required int months, bool refresh = false}) async =>
      Dashboard.fromJson(
        await _client.getObject(
          '$path?months=$months${refresh ? '&refresh=true' : ''}',
        ),
      );
}
