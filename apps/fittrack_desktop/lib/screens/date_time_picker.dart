import 'package:material_ui/material_ui.dart';

/// Asks for a date and then a time, starting from [initial] (device local time).
/// Returns null when either dialog is cancelled.
typedef DateTimePicker = Future<DateTime?> Function(
  BuildContext context,
  DateTime initial,
);

/// A date from the date picker and a time from the time picker as one local time.
DateTime combineLocalDateAndTime(DateTime date, TimeOfDay time) =>
    DateTime(date.year, date.month, date.day, time.hour, time.minute);

Future<DateTime?> pickLocalDateTime(
  BuildContext context,
  DateTime initial,
) async {
  final date = await showDatePicker(
    context: context,
    initialDate: initial,
    firstDate: DateTime(2020),
    lastDate: DateTime(2100),
    helpText: 'Datum objave',
  );
  if (date == null || !context.mounted) {
    return null;
  }
  final time = await showTimePicker(
    context: context,
    initialTime: TimeOfDay.fromDateTime(initial),
    helpText: 'Vrijeme objave',
  );
  return time == null ? null : combineLocalDateAndTime(date, time);
}
