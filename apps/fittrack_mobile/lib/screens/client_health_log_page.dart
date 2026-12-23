import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/date_range_filter.dart';
import '../widgets/load_error_view.dart';

/// A client's health log as the client's trainer reads it: newest day first,
/// with a date range. Nothing can be changed here.
class ClientHealthLogPage extends StatefulWidget {
  const ClientHealthLogPage({
    super.key,
    required this.service,
    required this.clientId,
    required this.clientName,
  });

  final TrainerClientService service;

  /// Used only in calls to the API, never shown.
  final int clientId;
  final String clientName;

  @override
  State<ClientHealthLogPage> createState() => _ClientHealthLogPageState();
}

class _ClientHealthLogPageState extends State<ClientHealthLogPage> {
  static const _pageSize = 20;

  final _items = <HealthLogEntry>[];
  DateTime? _firstDay;
  DateTime? _lastDay;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  String? _error;

  String? get _rangeError => DateRangeFilter.errorFor(_firstDay, _lastDay);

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
      final result = await widget.service.healthLogs(
        widget.clientId,
        page: page,
        pageSize: _pageSize,
        from: _firstDay,
        to: _lastDay,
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

  Future<void> _setRange(DateTime? firstDay, DateTime? lastDay) async {
    if (!mounted) {
      return;
    }
    setState(() {
      _firstDay = firstDay;
      _lastDay = lastDay;
      _items.clear();
      _totalCount = 0;
    });
    await _load(reset: true);
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      appBar: const PageAppBar(title: 'Dnevnik zdravlja'),
      body: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
            child: Text(widget.clientName, style: theme.textTheme.titleMedium),
          ),
          DateRangeFilter(
            firstDay: _firstDay,
            lastDay: _lastDay,
            onChanged: _setRange,
          ),
          Expanded(child: _buildBody(theme)),
        ],
      ),
    );
  }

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
                ? 'Ispravite datume da vidite unose.'
                : _firstDay != null || _lastDay != null
                ? 'Nema unosa u odabranom razdoblju.'
                : 'Klijent još nema unosa.',
            style: theme.textTheme.bodyLarge,
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    return RefreshIndicator(
      onRefresh: () => _load(reset: true),
      child: ListView.builder(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 16),
        itemCount: _items.length + 1,
        itemBuilder: (context, index) => index == _items.length
            ? _buildFooter(theme)
            : _buildItem(_items[index]),
      ),
    );
  }

  Widget _buildItem(HealthLogEntry entry) => Card(
    child: ListTile(
      title: Text(formatDate(entry.date)),
      subtitle: Text(
        '${WorkoutFormat.weight(entry.weightKg)} kg · ${entry.caloriesKcal} kcal',
      ),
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
    return _items.length < _totalCount
        ? Padding(
            padding: const EdgeInsets.all(8),
            child: TextButton(
              onPressed: _load,
              child: const Text('Učitaj još'),
            ),
          )
        : const SizedBox.shrink();
  }
}
