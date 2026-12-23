/// Input rules of the reports, matching the API's `ReportLimits` and
/// `ReportMessages`.
abstract final class ReportValidators {
  static const maxPeriodMonths = 24;

  /// Above this many rows the app does not build a PDF.
  static const maxRows = 1000;

  /// The server's limit of a search text.
  static const maxSearchLength = 100;

  /// The first day a report can start on.
  static final earliestDate = DateTime(2020);

  static const fromRequiredMessage = 'Odaberite datum "Od".';
  static const toRequiredMessage = 'Odaberite datum "Do".';
  static const dateOrderMessage = 'Datum "Do" ne može biti prije datuma "Od".';
  static const periodTooLongMessage =
      'Period može biti najviše $maxPeriodMonths mjeseca.';
  static const tooManyRowsMessage =
      'Izvještaj ima previše redova. Suzite parametre.';

  static String? from(DateTime? from) =>
      from == null ? fromRequiredMessage : null;

  /// Both days are inclusive and only their calendar date counts.
  static String? to(DateTime? from, DateTime? to) {
    if (to == null) {
      return toRequiredMessage;
    }
    if (from == null) {
      return null;
    }
    final first = DateTime.utc(from.year, from.month, from.day);
    final last = DateTime.utc(to.year, to.month, to.day);
    if (last.isBefore(first)) {
      return dateOrderMessage;
    }
    return last.isBefore(addMonths(first, maxPeriodMonths))
        ? null
        : periodTooLongMessage;
  }

  /// The same day [months] later (or earlier). A day the target month does not
  /// have becomes its last day, as `DateOnly.AddMonths` does on the server.
  static DateTime addMonths(DateTime date, int months) {
    final lastDay = DateTime.utc(date.year, date.month + months + 1, 0).day;
    return DateTime.utc(
      date.year,
      date.month + months,
      date.day < lastDay ? date.day : lastDay,
    );
  }
}
