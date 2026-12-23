import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/trainer_client_summary.dart';
import 'trainer_client_page.dart';

/// The trainer's clients with a confirmed plan: search, progress of each plan,
/// last weight and unread messages.
class TrainerClientsScreen extends StatefulWidget {
  const TrainerClientsScreen({
    super.key,
    required this.clients,
    required this.content,
    required this.exercises,
    required this.muscleGroups,
    required this.changes,
  });

  final TrainerClientService clients;
  final PlanStore content;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;

  /// Notifies when the unread messages change, so the list is read again.
  final Listenable changes;

  @override
  State<TrainerClientsScreen> createState() => _TrainerClientsScreenState();
}

class _TrainerClientsScreenState extends State<TrainerClientsScreen> {
  static const _pageSize = 20;
  static const _maxPageSize = 100;
  static const _searchDelay = Duration(milliseconds: 350);

  final _search = TextEditingController();
  final _items = <TrainerClient>[];
  Timer? _searchTimer;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    widget.changes.addListener(_refresh);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.changes.removeListener(_refresh);
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  Future<void> _load({bool reset = false}) => _fetch(
    page: reset ? 1 : _page + 1,
    pageSize: _pageSize,
    replace: reset,
    clearFirst: reset,
  );

  /// Reads the loaded rows again in one call, without emptying the list. Past
  /// the server's page limit it starts over from the first page.
  Future<void> _refresh() {
    final loaded = _page * _pageSize;
    final fits = loaded > 0 && loaded <= _maxPageSize;
    return _fetch(
      page: 1,
      pageSize: fits ? loaded : _pageSize,
      replace: true,
      keepPage: fits,
    );
  }

  Future<void> _fetch({
    required int page,
    required int pageSize,
    required bool replace,
    bool clearFirst = false,
    bool keepPage = false,
  }) async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
      if (clearFirst) {
        _items.clear();
        _page = 0;
        _totalCount = 0;
      }
    });
    try {
      final result = await widget.clients.list(
        page: page,
        pageSize: pageSize,
        search: _search.text,
      );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() {
        if (replace) {
          _items.clear();
        }
        _items.addAll(result.items);
        if (!keepPage) {
          _page = page;
        }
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

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, () => _load(reset: true));
  }

  Future<void> _open(TrainerClient client) async {
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => TrainerClientPage(
          clients: widget.clients,
          content: widget.content,
          exercises: widget.exercises,
          muscleGroups: widget.muscleGroups,
          clientId: client.clientId,
          clientName: client.clientName,
        ),
      ),
    );
    if (mounted) {
      await _refresh();
    }
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
            controller: _search,
            decoration: InputDecoration(
              labelText: 'Pretraga po klijentu ili planu',
              prefixIcon: const Icon(Icons.search),
              suffixIcon: _search.text.isEmpty
                  ? null
                  : IconButton(
                      icon: const Icon(Icons.clear),
                      tooltip: 'Očisti pretragu',
                      onPressed: () {
                        _search.clear();
                        _onSearchChanged('');
                      },
                    ),
            ),
            onChanged: _onSearchChanged,
          ),
          const SizedBox(height: 12),
          Expanded(child: _buildBody(Theme.of(context))),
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
        child: Text(
          _search.text.trim().isEmpty
              ? 'Nemate aktivnih klijenata.'
              : 'Nijedan klijent ne odgovara pretrazi.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return RefreshIndicator(
      onRefresh: _refresh,
      child: ListView.builder(
        itemCount: _items.length + 1,
        itemBuilder: (context, index) => index == _items.length
            ? _buildFooter(theme)
            : _buildRow(theme, _items[index]),
      ),
    );
  }

  Widget _buildRow(ThemeData theme, TrainerClient client) => Card(
    margin: const EdgeInsets.only(bottom: 12),
    child: InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: () => _open(client),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            TrainerClientSummary(client: client),
            for (final plan in client.plans) ...[
              const SizedBox(height: 8),
              Text(plan.planName, style: theme.textTheme.bodyMedium),
              Text(
                TrainerClientSummary.progressText(plan),
                style: theme.textTheme.bodySmall,
              ),
            ],
          ],
        ),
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
            TextButton(
              onPressed: _refresh,
              child: const Text('Pokušaj ponovo'),
            ),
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
        : const SizedBox(height: 16);
  }
}
