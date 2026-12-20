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
