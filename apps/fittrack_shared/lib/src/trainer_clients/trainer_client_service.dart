import '../api/api_client.dart';
import '../api/paged_result.dart';
import '../formatting/date_format.dart';
import '../health/health_log.dart';
import 'trainer_client.dart';

/// The calls for the clients of the signed in trainer.
class TrainerClientService {
  const TrainerClientService(this._client);

  static const path = '/trainer-clients';

  final ApiClient _client;

  Future<PagedResult<TrainerClient>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (search.trim().isNotEmpty) 'search': search.trim(),
      },
    ).query;
    return PagedResult.fromJson(
      await _client.getObject('$path?$query'),
      TrainerClient.fromJson,
    );
  }

  Future<TrainerClient> get(int clientId) async =>
      TrainerClient.fromJson(await _client.getObject('$path/$clientId'));

  /// [from] and [to] are calendar dates, both included.
  Future<PagedResult<HealthLogEntry>> healthLogs(
    int clientId, {
    required int page,
    required int pageSize,
    DateTime? from,
    DateTime? to,
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (from != null) 'from': formatApiDate(from),
        if (to != null) 'to': formatApiDate(to),
      },
    ).query;
    return PagedResult.fromJson(
      await _client.getObject('$path/$clientId/health-logs?$query'),
      HealthLogEntry.fromJson,
    );
  }
}
