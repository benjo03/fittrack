import 'dart:math';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The revenue of each month as a bar. Hovering a month shows its amount.
class RevenueChart extends StatelessWidget {
  const RevenueChart({super.key, required this.months});

  /// At least one month, the oldest first.
  final List<MonthlyRevenue> months;

  static const _height = 260.0;
  static const _axisWidth = 88.0;

  /// Longer periods label every second month, so the labels do not touch.
  static const _mostLabels = 12;

  static String monthLabel(MonthlyRevenue month) =>
      '${month.month.toString().padLeft(2, '0')}/${month.year}';

  static String tooltip(MonthlyRevenue month) =>
      '${monthLabel(month)}: ${PriceFormat.format(month.revenue)}';

  /// The top of the axis: the next 1, 2 or 5 times a power of ten.
  static double axisTop(double highest) {
    if (highest <= 0) {
      return 1;
    }
    final magnitude = pow(10, (log(highest) / ln10).floor()).toDouble();
    for (final step in const [1.0, 2.0, 5.0]) {
      if (highest <= step * magnitude) {
        return step * magnitude;
      }
    }
    return 10 * magnitude;
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Semantics(
      label: 'Grafikon prihoda po mjesecima',
      child: SizedBox(
        height: _height,
        child: Stack(
          children: [
            Positioned.fill(
              child: CustomPaint(
                painter: _RevenuePainter(
                  months: months,
                  labelEvery: (months.length / _mostLabels).ceil(),
                  barColor: theme.colorScheme.primary,
                  gridColor: theme.colorScheme.outlineVariant,
                  labelStyle: theme.textTheme.labelSmall!.copyWith(
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                ),
              ),
            ),
            Positioned.fill(
              left: _axisWidth,
              child: Row(
                children: [
                  for (final month in months)
                    Expanded(
                      child: Tooltip(
                        message: tooltip(month),
                        child: const SizedBox.expand(),
                      ),
                    ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _RevenuePainter extends CustomPainter {
  _RevenuePainter({
    required this.months,
    required this.labelEvery,
    required this.barColor,
    required this.gridColor,
    required this.labelStyle,
  });

  static const _axisHeight = 24.0;
  static const _inset = 8.0;
  static const _barShare = 0.6;

  final List<MonthlyRevenue> months;
  final int labelEvery;
  final Color barColor;
  final Color gridColor;
  final TextStyle labelStyle;

  @override
  void paint(Canvas canvas, Size size) {
    final plot = Rect.fromLTRB(
      RevenueChart._axisWidth,
      _inset,
      size.width,
      size.height - _axisHeight,
    );
    final top = RevenueChart.axisTop(
      months.map((month) => month.revenue).reduce(max),
    );

    final grid = Paint()..color = gridColor;
    for (final tick in [0.0, top / 2, top]) {
      final y = plot.bottom - tick / top * plot.height;
      canvas.drawLine(Offset(plot.left, y), Offset(plot.right, y), grid);
      final label = _text(PriceFormat.format(tick));
      label.paint(
        canvas,
        Offset(plot.left - label.width - 4, y - label.height / 2),
      );
      label.dispose();
    }

    final slot = plot.width / months.length;
    final bar = Paint()..color = barColor;
    for (var i = 0; i < months.length; i++) {
      final center = plot.left + slot * (i + 0.5);
      canvas.drawRect(
        Rect.fromLTRB(
          center - slot * _barShare / 2,
          plot.bottom - months[i].revenue / top * plot.height,
          center + slot * _barShare / 2,
          plot.bottom,
        ),
        bar,
      );
      // Counted from the newest month, so that one always has its label.
      if ((months.length - 1 - i) % labelEvery == 0) {
        final label = _text(RevenueChart.monthLabel(months[i]));
        label.paint(canvas, Offset(center - label.width / 2, plot.bottom + 6));
        label.dispose();
      }
    }
  }

  TextPainter _text(String text) => TextPainter(
    text: TextSpan(text: text, style: labelStyle),
    textDirection: TextDirection.ltr,
  )..layout();

  @override
  bool shouldRepaint(_RevenuePainter oldDelegate) =>
      oldDelegate.months != months ||
      oldDelegate.labelEvery != labelEvery ||
      oldDelegate.barColor != barColor ||
      oldDelegate.gridColor != gridColor ||
      oldDelegate.labelStyle != labelStyle;
}
