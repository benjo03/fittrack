import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../api/paged_result.dart';
import '../formatting/date_format.dart';
import '../validation/report_validators.dart';
import 'report.dart';

/// The data of the admin's reports. Every page of a report is read, because a
/// PDF holds all its rows.
class ReportService {
  const ReportService(this._client);

  static const revenuePath = '/reports/revenue';
  static const userActivityPath = '/reports/user-activity';
  static const _pageSize = 100;

  final ApiClient _client;

  /// [trainerId] null means every trainer. Throws [ApiException] with
  /// [ReportValidators.tooManyRowsMessage] when the report is too long.
  Future<RevenueReport> revenue({
    required DateTime from,
    required DateTime to,
    int? trainerId,
  }) async {
    final (json, rows) = await _readAll(revenuePath, {
      'from': formatApiDate(from),
      'to': formatApiDate(to),
      if (trainerId != null) 'trainerId': '$trainerId',
    }, RevenueReportRow.fromJson);
    return RevenueReport(
      rows: rows,
      totalRevenue: (json['totalRevenue'] as num).toDouble(),
      totalSoldPlans: json['totalSoldPlans'] as int,
      generatedAt: reportTime(json),
    );
  }

  Future<UserActivityReport> userActivity({
    required DateTime from,
    required DateTime to,
    String search = '',
  }) async {
    final (json, rows) = await _readAll(userActivityPath, {
      'from': formatApiDate(from),
      'to': formatApiDate(to),
      if (search.trim().isNotEmpty) 'search': search.trim(),
    }, UserActivityRow.fromJson);
    return UserActivityReport(
      rows: rows,
      totalCompletedWorkouts: json['totalCompletedWorkouts'] as int,
      totalHealthLogs: json['totalHealthLogs'] as int,
      totalPlansInPeriod: json['totalPlansInPeriod'] as int,
      generatedAt: reportTime(json),
    );
  }

  // Returns the first response, which carries the totals, and all rows.
  Future<(Map<String, dynamic>, List<T>)> _readAll<T>(
    String path,
    Map<String, String> parameters,
    T Function(Map<String, dynamic> item) rowFromJson,
  ) async {
    Future<Map<String, dynamic>> read(int page) {
      final query = Uri(
        queryParameters: {
          ...parameters,
          'page': '$page',
          'pageSize': '$_pageSize',
        },
      ).query;
      return _client.getObject('$path?$query');
    }

    PagedResult<T> rowsOf(Map<String, dynamic> json) =>
        PagedResult.fromJson(json['rows'] as Map<String, dynamic>, rowFromJson);

    final first = await read(1);
    final firstPage = rowsOf(first);
    if (firstPage.totalCount > ReportValidators.maxRows) {
      throw const ApiException(ReportValidators.tooManyRowsMessage);
    }

    final rows = [...firstPage.items];
    for (var page = 2; page <= firstPage.totalPages; page++) {
      rows.addAll(rowsOf(await read(page)).items);
    }
    return (first, rows);
  }
}
