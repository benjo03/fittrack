import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'catalog.dart';

/// The calls a client uses to browse plans and trainers.
class PlanCatalogService {
  PlanCatalogService(this._client);

  static const path = '/plan-catalog';
  static const plansPath = '/plans';
  static const trainersPath = '/trainers';

  final ApiClient _client;

  Future<PagedResult<CatalogPlan>> list({
    required int page,
    required int pageSize,
    CatalogFilter filter = const CatalogFilter(),
  }) async {
    final query = Uri(
      queryParameters: filter.toQuery(page: page, pageSize: pageSize),
    ).query;
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, CatalogPlan.fromJson);
  }

  Future<PlanDetails> details(int id) async =>
      PlanDetails.fromJson(await _client.getObject('$plansPath/$id'));

  Future<TrainerProfile> trainer(int id) async =>
      TrainerProfile.fromJson(await _client.getObject('$trainersPath/$id'));
}
