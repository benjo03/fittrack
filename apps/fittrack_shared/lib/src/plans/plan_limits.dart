/// Limits of a plan, equal to the API's `PlanLimits`.
abstract final class PlanLimits {
  static const nameMinLength = 2;
  static const nameMaxLength = 100;
  static const descriptionMaxLength = 2000;

  static const minWeeks = 1;
  static const maxWeeks = 52;

  static const minPrice = 2.0;
  static const maxPrice = 9999.99;
  static const priceDecimals = 2;

  static const maxPersonalPlans = 20;
  static const maxWorkouts = 7;
  static const maxExercisesPerWorkout = 15;
  static const maxSetsPerExercise = 10;

  static const minReps = 1;
  static const maxReps = 100;
  static const minRir = 0;
  static const maxRir = 10;
}
