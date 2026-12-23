import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'personal_plan.dart';
import 'plan.dart';
import 'plan_store.dart';

/// The calls for the signed in client's own plans.
class PersonalPlanService implements CreatingPlanStore {
  PersonalPlanService(this._client);

  static const path = '/personal-plans';

  final ApiClient _client;

  @override
  bool get isPersonal => true;

  @override
  bool get isContentOnly => false;

  Future<PagedResult<PersonalPlanListItem>> list({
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
    return PagedResult.fromJson(json, PersonalPlanListItem.fromJson);
  }

  @override
  Future<PlanDraft> get(int id) async => PlanDraft.fromJson(
    await _client.getObject('$path/$id'),
    isPersonal: true,
  );

  @override
  Future<PlanDraft> create(PlanDraft plan) async => PlanDraft.fromJson(
    await _client.postObject(path, plan.toJson()),
    isPersonal: true,
  );

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async => PlanDraft.fromJson(
    await _client.putObject('$path/$id', plan.toJson()),
    isPersonal: true,
  );

  Future<void> delete(int id) => _client.delete('$path/$id');
}
