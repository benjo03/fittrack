import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/client_plan_card.dart';
import '../widgets/load_error_view.dart';
import 'client_plan_details_page.dart';

/// Whose purchases a [ClientPlanListScreen] shows.
enum ClientPlanListMode {
  /// The signed in client's own plans ("Moji planovi").
  client,

  /// The paid requests for the signed in trainer ("Zahtjevi").
  trainer,
}

/// A list of purchases with a status filter and a search, newest first.
class ClientPlanListScreen extends StatefulWidget {
  const ClientPlanListScreen({
    super.key,
    required this.service,
    required this.mode,
  });

  final ClientPlanService service;
  final ClientPlanListMode mode;

  @override
  State<ClientPlanListScreen> createState() => _ClientPlanListScreenState();
}

class _ClientPlanListScreenState extends State<ClientPlanListScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);

  final _search = TextEditingController();
  final _items = <ClientPlanListItem>[];
  Timer? _searchTimer;

  late String? _status = widget.mode == ClientPlanListMode.trainer
      ? ClientPlanStatuses.pending
      : null;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  String? _error;

  bool get _isTrainer => widget.mode == ClientPlanListMode.trainer;

  bool get _hasMore => _items.length < _totalCount;

  @override
  void initState() {
    super.initState();
    widget.service.changed.addListener(_onChanged);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.service.changed.removeListener(_onChanged);
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  void _onChanged() => _load(reset: true);

  Future<void> _load({bool reset = false}) async {
    final loadId = ++_loadCount;
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
      if (reset) {
        _items.clear();
        _page = 0;
        _totalCount = 0;
      }
    });
    try {
      final result = _isTrainer
          ? await widget.service.listRequests(
              page: page,
              pageSize: _pageSize,
              status: _status,
              search: _search.text,
            )
          : await widget.service.listMine(
              page: page,
              pageSize: _pageSize,
              status: _status,
              search: _search.text,
            );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() {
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

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, () => _load(reset: true));
  }

  void _selectStatus(String? status) {
    _status = status;
    _load(reset: true);
  }

  Future<void> _open(ClientPlanListItem item) => Navigator.of(context).push(
    MaterialPageRoute<void>(
      builder: (_) => ClientPlanDetailsPage(
        service: widget.service,
        id: item.id,
        title: item.planName,
        isTrainer: _isTrainer,
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Padding(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
            controller: _search,
            decoration: InputDecoration(
              labelText: _isTrainer
                  ? 'Pretraga po klijentu ili planu'
                  : 'Pretraga po planu ili treneru',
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
          SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            child: Row(
              children: [
                ChoiceChip(
                  label: const Text('Svi'),
                  selected: _status == null,
                  onSelected: (_) => _selectStatus(null),
                ),
                for (final status in ClientPlanStatuses.all) ...[
                  const SizedBox(width: 8),
                  ChoiceChip(
                    label: Text(ClientPlanStatuses.label(status)),
                    selected: _status == status,
                    onSelected: (_) => _selectStatus(status),
                  ),
                ],
              ],
            ),
          ),
          const SizedBox(height: 12),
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
        child: Text(
          _search.text.trim().isNotEmpty
              ? 'Nijedan zahtjev ne odgovara pretrazi.'
              : _status != null
              ? 'Nema planova sa statusom „${ClientPlanStatuses.label(_status!)}”.'
              : _isTrainer
              ? 'Još nemate nijedan plaćeni zahtjev.'
              : 'Još niste kupili nijedan plan.',
          style: theme.textTheme.bodyLarge,
          textAlign: TextAlign.center,
        ),
      );
    }

    return ListView.builder(
      itemCount: _items.length + 1,
      itemBuilder: (context, index) => index == _items.length
          ? _buildFooter(theme)
          : ClientPlanCard(
              item: _items[index],
              showClient: _isTrainer,
              onTap: () => _open(_items[index]),
            ),
    );
  }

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
