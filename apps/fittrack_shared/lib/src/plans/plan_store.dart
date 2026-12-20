import 'plan.dart';

/// What the plan editor needs from a service: read, create and update one plan
/// draft. A trainer's plans and a client's own plans both provide it.
abstract interface class PlanStore {
  /// True for a client's own plans, which have no weeks, price or publishing.
  bool get isPersonal;

  Future<PlanDraft> get(int id);

  Future<PlanDraft> create(PlanDraft plan);

  Future<PlanDraft> update(int id, PlanDraft plan);
}
