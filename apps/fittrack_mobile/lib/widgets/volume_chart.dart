import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'load_error_view.dart';

/// The "Volumen" tab: one week at a time, a bar per muscle group.
class VolumeTab extends StatefulWidget {
  const VolumeTab({super.key, required this.service});

  final ProgressService service;

  @override
  State<VolumeTab> createState() => _VolumeTabState();
}

class _VolumeTabState extends State<VolumeTab>
    with AutomaticKeepAliveClientMixin {
  List<WeekVolume>? _weeks;
  int _index = 0;
  String? _error;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _weeks = null;
      _error = null;
    });
    try {
      final weeks = await widget.service.volume(ProgressPeriods.halfYear);
      if (mounted) {
        setState(() {
          _weeks = weeks;
          _index = weeks.length - 1;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final theme = Theme.of(context);
    final error = _error;
    if (error != null) {
      return LoadErrorView(message: error, onRetry: _load);
    }
    final weeks = _weeks;
    if (weeks == null) {
      return const Center(child: CircularProgressIndicator());
    }
    if (weeks.isEmpty) {
      return const Center(child: Text('Nema podataka o volumenu.'));
    }

    final week = weeks[_index];
    final isOldest = _index == 0;
    final isCurrent = _index == weeks.length - 1;
    // The groups come largest first, so the first one fills the whole width.
    final largest = week.muscleGroups.firstOrNull?.volumeKg ?? 0;

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Row(
          children: [
            IconButton(
              icon: const Icon(Icons.chevron_left),
              tooltip: isOldest
                  ? 'Ovo je najstarija sedmica u pregledu.'
                  : 'Prethodna sedmica',
              onPressed: isOldest ? null : () => setState(() => _index--),
            ),
            Expanded(
              child: Text(
                '${formatDate(week.weekStart)} – ${formatDate(week.weekEnd)}',
                style: theme.textTheme.titleSmall,
                textAlign: TextAlign.center,
              ),
            ),
            IconButton(
              icon: const Icon(Icons.chevron_right),
              tooltip: isCurrent
                  ? 'Ovo je tekuća sedmica.'
                  : 'Sljedeća sedmica',
              onPressed: isCurrent ? null : () => setState(() => _index++),
            ),
          ],
        ),
        const SizedBox(height: 16),
        if (week.muscleGroups.isEmpty)
          const Text(
            'Nema završenih treninga u ovoj sedmici.',
            textAlign: TextAlign.center,
          ),
        for (final group in week.muscleGroups) ...[
          Row(
            children: [
              Expanded(child: Text(group.muscleGroupName)),
              Text(WorkoutFormat.volume(group.volumeKg)),
            ],
          ),
          const SizedBox(height: 4),
          LinearProgressIndicator(
            value: largest == 0 ? 0 : group.volumeKg / largest,
            minHeight: 12,
            borderRadius: BorderRadius.circular(6),
          ),
          const SizedBox(height: 16),
        ],
      ],
    );
  }
}
