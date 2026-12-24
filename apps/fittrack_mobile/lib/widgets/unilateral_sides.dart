import 'dart:math';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The one value kept when a unilateral set becomes a normal one: the higher
/// side, or the only side that is filled in.
int? higherSide(int? left, int? right) =>
    left == null || right == null ? left ?? right : max(left, right);

/// Asks before a unilateral set becomes a normal one, only when the two sides
/// differ and one value would be lost. True means go on.
Future<bool> confirmUnilateralOff(
  BuildContext context, {
  required int? left,
  required int? right,
}) async {
  if (left == null || right == null || left == right) {
    return true;
  }
  return showConfirmDialog(
    context,
    title: 'Isključiti unilateralnu seriju?',
    message: 'Ostat će veća vrijednost: ${max(left, right)} ponavljanja.',
    confirmLabel: 'Isključi',
  );
}
