import 'package:fittrack_shared/fittrack_shared.dart';

import 'workout_fakes.dart';

/// Answers from memory and records the calls.
class FakeProgressService extends ProgressService {
  FakeProgressService({
    this.weightProgress = const WeightProgress(points: []),
    this.weeks = const [],
    this.recordList = const [],
  }) : super(workoutClient);

  WeightProgress weightProgress;
  List<WeekVolume> weeks;
  List<ExerciseRecord> recordList;
  ApiException? failure;
  final calls = <String>[];

  void _record(String call) {
    calls.add(call);
    final error = failure;
    if (error != null) {
      failure = null;
      throw error;
    }
  }

  @override
  Future<WeightProgress> weight(int weeks) async {
    _record('weight $weeks');
    return weightProgress;
  }

  @override
  Future<List<WeekVolume>> volume(int weeks) async {
    _record('volume $weeks');
    return this.weeks;
  }

  @override
  Future<PagedResult<ExerciseRecord>> records({
    required int page,
    required int pageSize,
  }) async {
    _record('records $page');
    return PagedResult(
      items: recordList.skip((page - 1) * pageSize).take(pageSize).toList(),
      page: page,
      pageSize: pageSize,
      totalCount: recordList.length,
      totalPages: (recordList.length / pageSize).ceil(),
    );
  }
}
