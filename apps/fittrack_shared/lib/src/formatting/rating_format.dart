/// How the rating of a plan or a trainer is written.
abstract final class RatingFormat {
  static const noRatings = 'Još nema ocjena';

  /// `4,5 (12 ocjena)`, or [noRatings] while nobody has rated.
  static String text(double? average, int count) {
    if (average == null || count == 0) {
      return noRatings;
    }
    final value = average.toStringAsFixed(1).replaceAll('.', ',');
    return '$value ($count ${_noun(count)})';
  }

  // Bosnian plural: 1 ocjena, 2-4 ocjene, 5-20 ocjena, 21 ocjena, 22 ocjene.
  static String _noun(int count) {
    final lastTwo = count % 100;
    final last = count % 10;
    if (lastTwo >= 11 && lastTwo <= 14) {
      return 'ocjena';
    }
    return last >= 2 && last <= 4 ? 'ocjene' : 'ocjena';
  }
}
