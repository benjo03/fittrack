/// How the reps of a set are written.
abstract final class RepsFormat {
  /// `10` for a fixed number, `8-12` for a range. An upper limit equal to the
  /// lower one is a fixed number too.
  static String format(int reps, int? repsMax) =>
      repsMax == null || repsMax == reps ? '$reps' : '$reps-$repsMax';
}
