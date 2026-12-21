import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import 'workout_details_page.dart';

/// Finished workouts, newest first, loaded page by page, with a date range.
class WorkoutHistoryPage extends StatefulWidget {
  const WorkoutHistoryPage({
    super.key,
    required this.service,
    required this.exercises,
  });

  final WorkoutService service;
  final ExerciseService exercises;

  @override
  State<WorkoutHistoryPage> createState() => _WorkoutHistoryPageState();
}

class _WorkoutHistoryPageState extends State<WorkoutHistoryPage> {
  static const _pageSize = 10;

  final _items = <WorkoutHistoryItem>[];
  DateTime? _firstDay;
  DateTime? _lastDay;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  String? _error;

  bool get _hasMore => _items.length < _totalCount;
  String? get _rangeError => WorkoutHistoryRange.validate(_firstDay, _lastDay);
  bool get _hasFilter => _firstDay != null || _lastDay != null;

  @override
  void initState() {
    super.initState();
    _load(reset: true);
  }

  Future<void> _load({bool reset = false}) async {
    if (_rangeError != null) {
      return;
    }
    final loadId = ++_loadCount;
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final result = await widget.service.history(
        page: page,
        pageSize: _pageSize,
        range: WorkoutHistoryRange.ofDays(_firstDay, _lastDay),
      );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() {
        if (reset) {
          _items.clear();
        }
        _items.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted && loadId == _loadCount) {
        setState(() => _isLoading = false);
      }
    }
  }

  Future<void> _pick({required bool isFirst}) async {
    final today = DateTime.now();
    final current = (isFirst ? _firstDay : _lastDay) ?? today;
    final picked = await showDatePicker(
      context: context,
      initialDate: current.isAfter(today) ? today : current,
      firstDate: DateTime(2020),
      lastDate: today,
      helpText: isFirst ? 'Početni datum' : 'Završni datum',
    );
    if (picked == null || !mounted) {
      return;
    }
    setState(() {
      if (isFirst) {
        _firstDay = picked;
      } else {
        _lastDay = picked;
      }
    });
    await _applyFilter();
  }

  Future<void> _applyFilter() async {
    if (_rangeError != null) {
      setState(() {
        _items.clear();
        _totalCount = 0;
      });
      return;
    }
    await _load(reset: true);
  }

  Future<void> _clear({bool? isFirst}) async {
    setState(() {
      if (isFirst == null || isFirst) {
        _firstDay = null;
      }
      if (isFirst == null || !isFirst) {
        _lastDay = null;
      }
    });
    await _applyFilter();
  }

  Future<void> _open(WorkoutHistoryItem item) async {
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => WorkoutDetailsPage(
          service: widget.service,
          exercises: widget.exercises,
          id: item.id,
          title: item.name,
        ),
      ),
    );
    if (mounted) {
      await _load(reset: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      appBar: const PageAppBar(title: 'Historija treninga'),
      body: Column(
        children: [
          _buildFilter(theme),
          Expanded(child: _buildBody(theme)),
        ],
      ),
    );
  }

  Widget _buildFilter(ThemeData theme) {
    final rangeError = _rangeError;
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: _dayButton('Od', _firstDay, isFirst: true)),
              const SizedBox(width: 8),
              Expanded(child: _dayButton('Do', _lastDay, isFirst: false)),
            ],
          ),
          if (rangeError != null)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Text(
                rangeError,
                style: theme.textTheme.bodySmall?.copyWith(
                  color: theme.colorScheme.error,
                ),
              ),
            ),
          Align(
            alignment: Alignment.centerRight,
            child: Tooltip(
              message: _hasFilter
                  ? 'Ukloni oba datuma'
                  : 'Datumi nisu odabrani.',
              child: TextButton(
                onPressed: _hasFilter ? () => _clear() : null,
                child: const Text('Poništi filter'),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _dayButton(String label, DateTime? value, {required bool isFirst}) =>
      value == null
      ? OutlinedButton.icon(
          onPressed: () => _pick(isFirst: isFirst),
          icon: const Icon(Icons.calendar_today),
          label: Text(label),
        )
      : InputChip(
          label: Text('$label: ${formatDate(value)}'),
          onPressed: () => _pick(isFirst: isFirst),
          onDeleted: () => _clear(isFirst: isFirst),
          deleteButtonTooltipMessage: 'Ukloni datum "$label"',
        );

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: () => _load(reset: true));
      }
      if (_isLoading) {
        return const Center(child: CircularProgressIndicator());
      }
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Text(
            _rangeError != null
                ? 'Ispravite datume da vidite treninge.'
                : _hasFilter
                ? 'Nema treninga u odabranom razdoblju.'
                : 'Još nemate završenih treninga.',
            style: theme.textTheme.bodyLarge,
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    return RefreshIndicator(
      onRefresh: () => _load(reset: true),
      child: ListView.builder(
        padding: const EdgeInsets.all(16),
        itemCount: _items.length + 1,
        itemBuilder: (context, index) => index == _items.length
            ? _buildFooter(theme)
            : _buildItem(theme, _items[index]),
      ),
    );
  }

  Widget _buildItem(ThemeData theme, WorkoutHistoryItem item) => Card(
    child: ListTile(
      onTap: () => _open(item),
      title: Text(item.name),
      subtitle: Text(
        '${formatDateTime(item.startedAt)}\n'
        '${WorkoutFormat.duration(item.duration)} · ${item.exerciseCount} vježbi · '
        '${item.completedSetCount} serija · ${WorkoutFormat.volume(item.volumeKg)}',
      ),
      isThreeLine: true,
      trailing: const Icon(Icons.chevron_right),
    ),
  );

  Widget _buildFooter(ThemeData theme) {
    if (_isLoading) {
      return const Padding(
        padding: EdgeInsets.all(16),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    final error = _error;
    if (error != null) {
      return Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          children: [
            Text(
              error,
              style: theme.textTheme.bodyMedium?.copyWith(
                color: theme.colorScheme.error,
              ),
              textAlign: TextAlign.center,
            ),
            TextButton(onPressed: _load, child: const Text('Pokušaj ponovo')),
          ],
        ),
      );
    }
    return _hasMore
        ? Padding(
            padding: const EdgeInsets.all(8),
            child: TextButton(
              onPressed: _load,
              child: const Text('Učitaj još'),
            ),
          )
        : const SizedBox(height: 16);
  }
}
