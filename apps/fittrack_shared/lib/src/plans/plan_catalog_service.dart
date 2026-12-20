import 'package:flutter/foundation.dart';

import '../api/api_client.dart';
import '../api/paged_result.dart';
import '../payments/purchase.dart';
import 'catalog.dart';

/// The calls a client uses to browse and buy plans and to read trainers.
class PlanCatalogService {
  PlanCatalogService(this._client);

  static const path = '/plan-catalog';
  static const plansPath = '/plans';
  static const trainersPath = '/trainers';
  static const clientPlansPath = '/client-plans';
  static const paymentsPath = '/payments';

  final ApiClient _client;

  /// Counts the payments the server has confirmed since the app started.
  /// Screens that list plans listen to it and read their list again, so a
  /// card shows "Plaćeno" without leaving and reopening the tab.
  final paymentsCompleted = ValueNotifier<int>(0);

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

  /// Starts a purchase. Only the plan is sent: the server decides the price.
  Future<PurchaseSession> purchase(int planId) async =>
      PurchaseSession.fromJson(
        await _client.postObject(clientPlansPath, {'planId': planId}),
      );

  /// Asks the server to check the payment with the payment provider. Safe to
  /// repeat.
  Future<PaymentStatusResult> verifyPayment(int paymentId) async {
    final result = PaymentStatusResult.fromJson(
      await _client.postObject('$paymentsPath/$paymentId/verify', const {}),
    );
    if (result.isPaid) {
      paymentsCompleted.value++;
    }
    return result;
  }
}
