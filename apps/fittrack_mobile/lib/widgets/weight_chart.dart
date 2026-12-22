import 'dart:math';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'load_error_view.dart';

/// The "Težina" tab: the period, the chart and what changed in it.
class WeightTab extends StatefulWidget {
  const WeightTab({super.key, required this.service});

  final ProgressService service;

  @override
  State<WeightTab> createState() => _WeightTabState();
}

class _WeightTabState extends State<WeightTab>
    with AutomaticKeepAliveClientMixin {
  int _weeks = ProgressPeriods.quarter;
  int _loadCount = 0;
  WeightProgress? _progress;
  String? _error;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final loadId = ++_loadCount;
    setState(() {
      _progress = null;
      _error = null;
    });
    try {
      final progress = await widget.service.weight(_weeks);
      if (mounted && loadId == _loadCount) {
        setState(() => _progress = progress);
      }
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        setState(() => _error = error.message);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        SegmentedButton<int>(
          showSelectedIcon: false,
          segments: [
            for (final weeks in ProgressPeriods.all)
              ButtonSegment(
                value: weeks,
                label: Text(ProgressPeriods.label(weeks)),
              ),
          ],
          selected: {_weeks},
          onSelectionChanged: (selection) {
            _weeks = selection.single;
            _load();
          },
        ),
        const SizedBox(height: 16),
        ..._content(),
      ],
    );
  }

  List<Widget> _content() {
    final error = _error;
    if (error != null) {
      return [LoadErrorView(message: error, onRetry: _load)];
    }
    final progress = _progress;
    if (progress == null) {
      return const [Center(child: CircularProgressIndicator())];
    }
    final target = progress.targetWeightKg;
    final targetDate = progress.targetDate;
    final points = progress.points;
    return [
      if (points.isEmpty) ...[
        const Text('Nema unosa težine u ovom periodu.'),
        if (target != null) Text(WeightChart.targetLabel(target)),
      ] else ...[
        WeightChart(progress: progress),
        const SizedBox(height: 12),
        Text(
          'Prvi unos: ${_kg(points.first.weightKg)} · '
          'Posljednji: ${_kg(points.last.weightKg)} · '
          'Promjena: ${_change(points.last.weightKg - points.first.weightKg)}',
        ),
      ],
      if (targetDate != null) ...[
        const SizedBox(height: 4),
        Text('Ciljni datum: ${formatDate(targetDate)}'),
      ],
    ];
  }

  static String _kg(double value) => '${WorkoutFormat.weight(value)} kg';

  // Rounded first, so that floating point noise is never shown as "-0".
  static String _change(double difference) {
    final rounded = (difference * 100).round() / 100;
    return rounded > 0 ? '+${_kg(rounded)}' : _kg(rounded == 0 ? 0 : rounded);
  }
}

/// The vertical range of the weight chart.
class WeightScale {
  /// Covers every weight and the target. A flat series (also a single point)
  /// gets one kilogram above and below, so its line runs through the middle.
  factory WeightScale.of(Iterable<double> weights, double? target) {
    final values = [...weights, ?target];
    final low = values.reduce(min);
    final high = values.reduce(max);
    final padding = max((high - low) * 0.1, 1.0);
    return WeightScale._(low - padding, high + padding);
  }

  const WeightScale._(this.bottom, this.top);

  final double bottom;
  final double top;

  /// Where [weight] lies: 0 at the bottom, 1 at the top.
  double position(double weight) => (weight - bottom) / (top - bottom);

  /// The labels of the axis, bottom to top, with a decimal comma.
  List<double> get ticks => [bottom, (bottom + top) / 2, top];

  static String label(double weight) =>
      weight.toStringAsFixed(1).replaceAll('.', ',');
}

/// The weight line of a period, with the target as a dashed line. [progress]
/// has at least one point.
class WeightChart extends StatelessWidget {
  const WeightChart({super.key, required this.progress});

  final WeightProgress progress;

  static const _height = 240.0;

  static String targetLabel(double target) =>
      'Cilj: ${WorkoutFormat.weight(target)} kg';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final target = progress.targetWeightKg;
    final points = progress.points;

    return Semantics(
      label: [
        'Grafikon težine od ${formatDate(points.first.date)} do ${formatDate(points.last.date)}',
        if (target != null) targetLabel(target),
      ].join('. '),
      child: SizedBox(
        height: _height,
        width: double.infinity,
        child: CustomPaint(
          painter: _WeightPainter(
            progress: progress,
            lineColor: theme.colorScheme.primary,
            targetColor: theme.colorScheme.tertiary,
            gridColor: theme.colorScheme.outlineVariant,
            labelStyle: theme.textTheme.labelSmall!.copyWith(
              color: theme.colorScheme.onSurfaceVariant,
            ),
          ),
        ),
      ),
    );
  }
}

class _WeightPainter extends CustomPainter {
  _WeightPainter({
    required this.progress,
    required this.lineColor,
    required this.targetColor,
    required this.gridColor,
    required this.labelStyle,
  });

  static const _axisWidth = 44.0;
  static const _axisHeight = 24.0;
  static const _inset = 8.0;
  static const _dash = 6.0;
  static const _gap = 4.0;

  final WeightProgress progress;
  final Color lineColor;
  final Color targetColor;
  final Color gridColor;
  final TextStyle labelStyle;

  @override
  void paint(Canvas canvas, Size size) {
    final points = progress.points;
    final target = progress.targetWeightKg;
    final scale = WeightScale.of(points.map((p) => p.weightKg), target);
    final plot = Rect.fromLTRB(
      _axisWidth,
      _inset,
      size.width - _inset,
      size.height - _axisHeight,
    );
    double y(double weight) =>
        plot.bottom - scale.position(weight) * plot.height;

    final grid = Paint()..color = gridColor;
    for (final tick in scale.ticks) {
      canvas.drawLine(
        Offset(plot.left, y(tick)),
        Offset(plot.right, y(tick)),
        grid,
      );
      final label = _text(WeightScale.label(tick), labelStyle);
      label.paint(
        canvas,
        Offset(plot.left - label.width - 4, y(tick) - label.height / 2),
      );
      label.dispose();
    }

    // Days are counted on UTC dates, so a clock change cannot shift a point.
    int day(DateTime date) =>
        DateTime.utc(date.year, date.month, date.day).millisecondsSinceEpoch ~/
        Duration.millisecondsPerDay;
    final firstDay = day(points.first.date);
    final span = day(points.last.date) - firstDay;
    double x(DateTime date) => span == 0
        ? plot.center.dx
        : plot.left + (day(date) - firstDay) / span * plot.width;

    final line = Path();
    for (var i = 0; i < points.length; i++) {
      final offset = Offset(x(points[i].date), y(points[i].weightKg));
      i == 0
          ? line.moveTo(offset.dx, offset.dy)
          : line.lineTo(offset.dx, offset.dy);
      canvas.drawCircle(offset, 3, Paint()..color = lineColor);
    }
    canvas.drawPath(
      line,
      Paint()
        ..color = lineColor
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2,
    );

    if (target != null) {
      final dashes = Path();
      for (var left = plot.left; left < plot.right; left += _dash + _gap) {
        dashes
          ..moveTo(left, y(target))
          ..lineTo(min(left + _dash, plot.right), y(target));
      }
      canvas.drawPath(
        dashes,
        Paint()
          ..color = targetColor
          ..style = PaintingStyle.stroke
          ..strokeWidth = 2,
      );
      final label = _text(
        WeightChart.targetLabel(target),
        labelStyle.copyWith(color: targetColor),
      );
      label.paint(
        canvas,
        Offset(plot.right - label.width, y(target) - label.height - 2),
      );
      label.dispose();
    }

    void dateLabel(DateTime date, double center) {
      final label = _text(formatDate(date), labelStyle);
      final left = (center - label.width / 2).clamp(
        plot.left,
        size.width - label.width,
      );
      label.paint(canvas, Offset(left, plot.bottom + 6));
      label.dispose();
    }

    dateLabel(points.first.date, x(points.first.date));
    if (span > 0) {
      dateLabel(points.last.date, x(points.last.date));
    }
  }

  TextPainter _text(String text, TextStyle style) => TextPainter(
    text: TextSpan(text: text, style: style),
    textDirection: TextDirection.ltr,
  )..layout();

  @override
  bool shouldRepaint(_WeightPainter oldDelegate) =>
      oldDelegate.progress != progress ||
      oldDelegate.lineColor != lineColor ||
      oldDelegate.targetColor != targetColor ||
      oldDelegate.gridColor != gridColor ||
      oldDelegate.labelStyle != labelStyle;
}
