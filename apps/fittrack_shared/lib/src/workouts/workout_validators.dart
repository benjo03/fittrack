/// Input rules of a logged set, matching the API's `WorkoutLimits` and
/// `WorkoutMessages`.
abstract final class WorkoutValidators {
  static const minWeight = 0.0;
  static const maxWeight = 1000.0;
  static const minReps = 1;
  static const maxReps = 100;
  static const minRir = 0;
  static const maxRir = 10;
  static const maxExercises = 30;
  static const maxSetsPerExercise = 20;

  static const weightMessage = 'Težina mora biti između 0 i 1000 kg.';
  static const repsMessage = 'Broj ponavljanja mora biti između 1 i 100.';
  static const repsLeftMessage =
      'Ponavljanja lijevo moraju biti između 1 i 100.';
  static const repsRightMessage =
      'Ponavljanja desno moraju biti između 1 i 100.';
  static const rirMessage = 'RIR mora biti između 0 i 10.';

  /// Reads a weight typed with a comma or a dot. Null when it is not a number.
  static double? parseWeight(String value) =>
      double.tryParse(value.trim().replaceAll(',', '.'));

  /// A weight of 0 is allowed (body weight). An empty field counts as 0.
  static String? weight(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return null;
    }
    final number = parseWeight(text);
    return number == null || number < minWeight || number > maxWeight
        ? weightMessage
        : null;
  }

  static String? reps(int? value) => _isRepCount(value) ? null : repsMessage;

  /// The reps of one side of a unilateral set.
  static String? repsLeft(int? value) =>
      _isRepCount(value) ? null : repsLeftMessage;

  static String? repsRight(int? value) =>
      _isRepCount(value) ? null : repsRightMessage;

  static bool _isRepCount(int? value) =>
      value != null && value >= minReps && value <= maxReps;

  /// RIR may be left out.
  static String? rir(int? value) =>
      value != null && (value < minRir || value > maxRir) ? rirMessage : null;
}
