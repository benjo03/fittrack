import 'package:flutter/foundation.dart';

import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'client_plan.dart';

/// The calls for purchases of plans: lists for each role, details with the
/// history, and the status changes.
class ClientPlanService {
  ClientPlanService(this._client);

  static const path = '/client-plans';

  final ApiClient _client;

  /// Raised after every status change, so lists of plans can read again.
  final changed = ValueNotifier<int>(0);

  /// The signed in client's own purchases.
  Future<PagedResult<ClientPlanListItem>> listMine({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) => _list('$path/mine', page, pageSize, status, search);

  /// Paid requests for the signed in trainer.
  Future<PagedResult<ClientPlanListItem>> listRequests({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) => _list('$path/requests', page, pageSize, status, search);

  /// Every purchase, for the admin.
  Future<PagedResult<ClientPlanListItem>> listAll({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) => _list(path, page, pageSize, status, search);

  Future<ClientPlanDetails> details(int id) async =>
      ClientPlanDetails.fromJson(await _client.getObject('$path/$id'));

  Future<ClientPlanDetails> accept(int id) => _act(id, 'accept');

  Future<ClientPlanDetails> reject(int id, String reason) =>
      _act(id, 'reject', reason);

  Future<ClientPlanDetails> cancel(int id, String reason) =>
      _act(id, 'cancel', reason);

  Future<ClientPlanDetails> complete(int id) => _act(id, 'complete');

  /// Rates the trainer of a completed purchase. Raises [changed], because the
  /// ratings in the catalog are different afterwards.
  Future<ClientPlanDetails> review(int id, int rating, String? comment) async {
    final result = ClientPlanDetails.fromJson(
      await _client.postObject('$path/$id/review', {
        'rating': rating,
        'comment': ?comment,
      }),
    );
    changed.value++;
    return result;
  }

  Future<PagedResult<ClientPlanListItem>> _list(
    String route,
    int page,
    int pageSize,
    String? status,
    String search,
  ) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        'status': ?status,
        if (search.trim().isNotEmpty) 'search': search.trim(),
      },
    ).query;
    final json = await _client.getObject('$route?$query');
    return PagedResult.fromJson(json, ClientPlanListItem.fromJson);
  }

  Future<ClientPlanDetails> _act(
    int id,
    String action, [
    String? reason,
  ]) async {
    final result = ClientPlanDetails.fromJson(
      await _client.postObject('$path/$id/$action', {'reason': ?reason}),
    );
    changed.value++;
    return result;
  }
}
