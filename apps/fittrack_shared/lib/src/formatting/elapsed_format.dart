/// A running time as `H:MM:SS`. A negative value, from a phone clock behind
/// the server, is shown as zero.
String formatElapsed(Duration value) {
  final elapsed = value.isNegative ? Duration.zero : value;
  String two(int number) => number.toString().padLeft(2, '0');
  return '${elapsed.inHours}:${two(elapsed.inMinutes % 60)}:'
      '${two(elapsed.inSeconds % 60)}';
}
