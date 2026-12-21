/// Shows a server time (UTC) in the local time zone as `31.12.2026. 18:05`.
String formatDateTime(DateTime value) {
  final local = value.toLocal();
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(local.day)}.${two(local.month)}.${local.year}. '
      '${two(local.hour)}:${two(local.minute)}';
}

/// Reads a server time. The API stores UTC, but a value read back from the
/// database can come without the `Z`, which Dart would take as local time.
DateTime parseServerTime(String value) {
  final hasZone =
      value.endsWith('Z') || RegExp(r'[+-]\d\d:\d\d$').hasMatch(value);
  return DateTime.parse(hasZone ? value : '${value}Z');
}

/// Shows a calendar date as `31.12.2026.`.
String formatDate(DateTime value) {
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(value.day)}.${two(value.month)}.${value.year}.';
}

/// Shows the time of a server time in the local time zone as `18:05`.
String formatTime(DateTime value) {
  final local = value.toLocal();
  String two(int number) => number.toString().padLeft(2, '0');
  return '${two(local.hour)}:${two(local.minute)}';
}

/// How many calendar days (in the local time zone) [value] lies before [now].
/// Days are counted on dates, so a daylight saving change cannot shift them.
int _daysBefore(DateTime value, DateTime now) {
  final local = value.toLocal();
  final today = now.toLocal();
  return DateTime.utc(
    today.year,
    today.month,
    today.day,
  ).difference(DateTime.utc(local.year, local.month, local.day)).inDays;
}

/// True when both server times fall on the same calendar day of the device.
bool isSameLocalDay(DateTime a, DateTime b) => _daysBefore(a, b) == 0;

/// The label of a day in a chat: `Danas`, `Jučer`, otherwise `31.12.2026.`.
/// [now] is only for tests.
String formatDayLabel(DateTime value, {DateTime? now}) =>
    switch (_daysBefore(value, now ?? DateTime.now())) {
      0 => 'Danas',
      1 => 'Jučer',
      _ => formatDate(value.toLocal()),
    };

/// The time of the last message in a list: `18:05` today, `Jučer` yesterday,
/// otherwise `31.12.2026.`. [now] is only for tests.
String formatListTime(DateTime value, {DateTime? now}) {
  final current = now ?? DateTime.now();
  return _daysBefore(value, current) == 0
      ? formatTime(value)
      : formatDayLabel(value, now: current);
}

/// A calendar date as the API reads it: `2026-12-31`.
String formatApiDate(DateTime value) {
  String two(int number) => number.toString().padLeft(2, '0');
  return '${value.year.toString().padLeft(4, '0')}-${two(value.month)}-${two(value.day)}';
}

/// Reads a calendar date of the API (`2026-12-31`) as a local date without a time.
DateTime parseApiDate(String value) {
  final parsed = DateTime.parse(value);
  return DateTime(parsed.year, parsed.month, parsed.day);
}
