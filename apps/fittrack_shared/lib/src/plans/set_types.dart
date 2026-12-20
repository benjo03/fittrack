/// Set types, equal to the names of the API's `SetType` enum.
abstract final class SetTypes {
  static const normal = 'Normal';
  static const warmUp = 'WarmUp';

  static const all = [normal, warmUp];

  /// The name shown to the user.
  static String label(String type) => switch (type) {
    warmUp => 'Zagrijavanje',
    _ => 'Radna serija',
  };
}
