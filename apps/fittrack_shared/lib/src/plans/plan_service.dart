import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'plan.dart';
import 'plan_store.dart';

/// The calls for the trainer's own plans.
class PlanService implements CreatingPlanStore {
  PlanService(this._client);

  static const path = '/plans';

  final ApiClient _client;

  @override
  bool get isPersonal => false;

  @override
  bool get isContentOnly => false;

  Future<PagedResult<PlanListItem>> list({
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
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, PlanListItem.fromJson);
  }

  @override
  Future<PlanDraft> get(int id) async =>
      PlanDraft.fromJson(await _client.getObject('$path/$id'));

  @override
  Future<PlanDraft> create(PlanDraft plan) async =>
      PlanDraft.fromJson(await _client.postObject(path, plan.toJson()));

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async =>
      PlanDraft.fromJson(await _client.putObject('$path/$id', plan.toJson()));

  Future<void> publish(int id) => _client.post('$path/$id/publish');

  Future<void> unpublish(int id) => _client.post('$path/$id/unpublish');

  Future<void> delete(int id) => _client.delete('$path/$id');
}
