import 'plan.dart';

/// What the plan editor needs to change a plan: read one draft and save it. A
/// trainer's plans, a client's own plans and the copy a trainer edits for a
/// client provide it.
abstract interface class PlanStore {
  /// True for a client's own plans, which have no weeks, price or publishing.
  bool get isPersonal;

  /// True for a client's copy of a bought plan: only its workouts change.
  bool get isContentOnly;

  Future<PlanDraft> get(int id);

  Future<PlanDraft> update(int id, PlanDraft plan);
}

/// A store in which the editor can also create plans.
abstract interface class CreatingPlanStore implements PlanStore {
  Future<PlanDraft> create(PlanDraft plan);
}
