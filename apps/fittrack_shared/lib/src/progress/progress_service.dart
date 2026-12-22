import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'progress.dart';

/// The calls for the progress of a client.
class ProgressService {
  const ProgressService(this._client);

  static const path = '/progress';

  final ApiClient _client;

  Future<WeightProgress> weight(int weeks) async => WeightProgress.fromJson(
    await _client.getObject('$path/weight?weeks=$weeks'),
  );

  /// Every week of the period, oldest first.
  Future<List<WeekVolume>> volume(int weeks) async {
    final json = await _client.getObject('$path/volume?weeks=$weeks');
    return [
      for (final week in json['weeks'] as List<dynamic>)
        WeekVolume.fromJson(week as Map<String, dynamic>),
    ];
  }

  Future<PagedResult<ExerciseRecord>> records({
    required int page,
    required int pageSize,
  }) async => PagedResult.fromJson(
    await _client.getObject('$path/records?page=$page&pageSize=$pageSize'),
    ExerciseRecord.fromJson,
  );
}
