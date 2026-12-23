import '../api/api_client.dart';
import '../client_plans/client_plan_service.dart';
import 'plan.dart';
import 'plan_store.dart';

/// The workouts of a client's copy of a plan, as its trainer edits them. The
/// ids given to [get] and [update] are purchase ids.
class ClientPlanContentStore implements PlanStore {
  const ClientPlanContentStore(this._client);

  final ApiClient _client;

  @override
  bool get isPersonal => false;

  @override
  bool get isContentOnly => true;

  String _path(int clientPlanId) =>
      '${ClientPlanService.path}/$clientPlanId/content';

  @override
  Future<PlanDraft> get(int id) async =>
      PlanDraft.fromContentJson(await _client.getObject(_path(id)));

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async =>
      PlanDraft.fromContentJson(
        await _client.putObject(_path(id), plan.toJson()),
      );
}
