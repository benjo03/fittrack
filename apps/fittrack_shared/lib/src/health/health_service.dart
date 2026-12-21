import '../api/api_client.dart';
import '../api/paged_result.dart';
import '../formatting/date_format.dart';
import 'health_log.dart';

/// The calls for the health log and the goal of a client.
class HealthService {
  const HealthService(this._client);

  static const logPath = '/health-logs';
  static const goalPath = '/goals';

  final ApiClient _client;

  /// [from] and [to] are calendar dates, both included.
  Future<PagedResult<HealthLogEntry>> list({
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
      await _client.getObject('$logPath?$query'),
      HealthLogEntry.fromJson,
    );
  }

  Future<HealthLogEntry> create({
    required DateTime date,
    required double weightKg,
    required int caloriesKcal,
  }) async => HealthLogEntry.fromJson(
    await _client.postObject(logPath, _body(date, weightKg, caloriesKcal)),
  );

  Future<HealthLogEntry> update(
    int id, {
    required DateTime date,
    required double weightKg,
    required int caloriesKcal,
  }) async => HealthLogEntry.fromJson(
    await _client.putObject(
      '$logPath/$id',
      _body(date, weightKg, caloriesKcal),
    ),
  );

  Future<void> delete(int id) => _client.delete('$logPath/$id');

  /// Null until the user has chosen a goal.
  Future<Goal?> currentGoal() async {
    final json = await _client.getOptionalObject('$goalPath/current');
    return json == null ? null : Goal.fromJson(json);
  }

  Future<PagedResult<Goal>> goalHistory({
    required int page,
    required int pageSize,
  }) async => PagedResult.fromJson(
    await _client.getObject('$goalPath?page=$page&pageSize=$pageSize'),
    Goal.fromJson,
  );

  /// The target weight and date come together or not at all, and not for a
  /// maintain goal.
  Future<Goal> setGoal(
    String goalType, {
    double? targetWeightKg,
    DateTime? targetDate,
  }) async => Goal.fromJson(
    await _client.putObject('$goalPath/current', {
      'goalType': goalType,
      'targetWeightKg': targetWeightKg,
      'targetDate': targetDate == null ? null : formatApiDate(targetDate),
    }),
  );

  static Map<String, dynamic> _body(
    DateTime date,
    double weightKg,
    int caloriesKcal,
  ) => {
    'date': formatApiDate(date),
    'weightKg': weightKg,
    'caloriesKcal': caloriesKcal,
  };
}
