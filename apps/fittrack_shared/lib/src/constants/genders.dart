/// Gender values of the API and the words shown for them.
abstract final class Genders {
  static const male = 'Male';
  static const female = 'Female';

  static const all = [male, female];

  static String label(String gender) => switch (gender) {
    male => 'Muško',
    female => 'Žensko',
    _ => gender,
  };
}
