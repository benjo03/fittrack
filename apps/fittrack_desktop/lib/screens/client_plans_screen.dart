import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Every purchase of a plan, with search by client, trainer or plan, a status
/// filter, the status history and the admin's cancel with a reason.
class ClientPlansScreen extends StatefulWidget {
  const ClientPlansScreen({super.key, required this.service});

  final ClientPlanService service;

  @override
  State<ClientPlansScreen> createState() => _ClientPlansScreenState();
}

class _ClientPlansScreenState extends State<ClientPlansScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _busyReason = 'Promjena je u toku.';

  final _search = TextEditingController();
  Timer? _searchTimer;

  PagedResult<ClientPlanListItem>? _result;
  String? _status;
  String? _error;
  bool _isLoading = true;
  bool _isBusy = false;
  int _page = 1;
  int _loadCount = 0;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      var result = await widget.service.listAll(
        page: _page,
        pageSize: _pageSize,
        status: _status,
        search: _search.text,
      );
      // The last item of the last page left the filter.
      if (result.items.isEmpty && _page > 1) {
        _page = result.totalPages < 1 ? 1 : result.totalPages;
        result = await widget.service.listAll(
          page: _page,
          pageSize: _pageSize,
          status: _status,
          search: _search.text,
        );
      }
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() => _result = result);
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

  void _restartFromFirstPage() {
    _page = 1;
    _result = null;
    _load();
  }

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, _restartFromFirstPage);
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  Future<void> _cancel(ClientPlanListItem item) async {
    final refundText = item.isPaid
        ? 'Uplaćeni iznos od ${PriceFormat.format(item.amount)} bit će vraćen '
              'klijentu u cijelosti.'
        : 'Plan nije plaćen, pa povrat nije potreban.';
    final done = await showReasonDialog(
      context,
      title: 'Otkazivanje plana klijenta ${item.clientName}',
      intro:
          'Otkazivanje se ne može poništiti. $refundText Klijent dobija '
          'e-mail s razlogom.',
      submitLabel: 'Otkaži plan',
      onSubmit: (reason) => widget.service.cancel(item.id, reason),
    );
    if (!mounted) {
      return;
    }
    if (done) {
      _showMessage(
        item.isPaid
            ? 'Plan „${item.planName}” je otkazan. Klijentu je vraćen '
                  'uplaćeni iznos.'
            : 'Plan „${item.planName}” je otkazan.',
      );
    }
    // Also after closing: another user may have changed it in the meantime.
    await _load();
  }

  Future<void> _showHistory(ClientPlanListItem item) async {
    setState(() => _isBusy = true);
    try {
      final details = await widget.service.details(item.id);
      if (!mounted) {
        return;
      }
      await showDialog<void>(
        context: context,
        builder: (_) => _HistoryDialog(details: details),
      );
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Planovi klijenata'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                SizedBox(
                  width: 360,
                  child: TextField(
                    controller: _search,
                    decoration: InputDecoration(
                      labelText: 'Pretraga po klijentu, treneru ili planu',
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
                ),
                const SizedBox(width: 16),
                SizedBox(
                  width: 240,
                  child: DropdownButtonFormField<String?>(
                    initialValue: _status,
                    decoration: const InputDecoration(labelText: 'Status'),
                    items: [
                      const DropdownMenuItem<String?>(
                        child: Text('Svi statusi'),
                      ),
                      for (final status in ClientPlanStatuses.all)
                        DropdownMenuItem<String?>(
                          value: status,
                          child: Text(ClientPlanStatuses.label(status)),
                        ),
                    ],
                    onChanged: (status) {
                      _status = status;
                      _restartFromFirstPage();
                    },
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),
            Expanded(child: _buildBody(Theme.of(context))),
            _buildPager(),
          ],
        ),
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    final result = _result;
    final error = _error;

    if (error != null && result == null) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(error, style: TextStyle(color: theme.colorScheme.error)),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: _load,
              child: const Text('Pokušaj ponovo'),
            ),
          ],
        ),
      );
    }
    if (result == null) {
      return const Center(child: CircularProgressIndicator());
    }
    if (result.items.isEmpty) {
      return Center(
        child: Text(
          _search.text.trim().isNotEmpty || _status != null
              ? 'Nijedan plan klijenta ne odgovara pretrazi.'
              : 'Još nema kupljenih planova.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return Column(
      children: [
        if (_isLoading) const LinearProgressIndicator(),
        Expanded(
          child: ListView.separated(
            itemCount: result.items.length,
            separatorBuilder: (_, _) => const Divider(height: 1),
            itemBuilder: (_, index) => _buildRow(result.items[index]),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(ClientPlanListItem item) {
    final isOpen =
        item.status == ClientPlanStatuses.pending ||
        item.status == ClientPlanStatuses.confirmed;
    final cancelReason = _isBusy
        ? _busyReason
        : isOpen
        ? null
        : 'Plan je već ${item.status == ClientPlanStatuses.cancelled ? 'otkazan' : 'završen'}.';
    final money = item.isRefunded
        ? 'Vraćeno ${PriceFormat.format(item.refundedAmount)}'
        : item.isPaid
        ? 'Plaćeno ${PriceFormat.format(item.amount)}'
        : 'Nije plaćeno';
    final period = item.startDate != null && item.endDate != null
        ? ' · ${formatDate(item.startDate!)} – ${formatDate(item.endDate!)}'
        : '';

    return ListTile(
      key: ValueKey('client-plan-${item.id}'),
      isThreeLine: true,
      title: Text(
        '${item.planName} · ${ClientPlanStatuses.label(item.status)}',
      ),
      subtitle: Text(
        'Klijent: ${item.clientName} · Trener: ${item.trainerName}\n'
        '$money$period · Zahtjev poslan: ${formatDateTime(item.createdAt)}',
      ),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          OutlinedButton(
            onPressed: _isBusy ? null : () => _showHistory(item),
            child: const Text('Historija'),
          ),
          const SizedBox(width: 8),
          Tooltip(
            message: cancelReason ?? '',
            child: OutlinedButton(
              onPressed: cancelReason == null ? () => _cancel(item) : null,
              child: const Text('Otkaži'),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildPager() {
    final result = _result;
    if (result == null || result.totalPages <= 1) {
      return const SizedBox(height: 8);
    }

    return Padding(
      padding: const EdgeInsets.only(top: 8),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          IconButton(
            icon: const Icon(Icons.chevron_left),
            tooltip: _page > 1 ? 'Prethodna stranica' : 'Ovo je prva stranica.',
            onPressed: _page > 1 && !_isLoading
                ? () {
                    _page -= 1;
                    _load();
                  }
                : null,
          ),
          Text('Stranica $_page od ${result.totalPages}'),
          IconButton(
            icon: const Icon(Icons.chevron_right),
            tooltip: _page < result.totalPages
                ? 'Sljedeća stranica'
                : 'Ovo je posljednja stranica.',
            onPressed: _page < result.totalPages && !_isLoading
                ? () {
                    _page += 1;
                    _load();
                  }
                : null,
          ),
        ],
      ),
    );
  }
}

class _HistoryDialog extends StatelessWidget {
  const _HistoryDialog({required this.details});

  static const _width = 520.0;

  final ClientPlanDetails details;

  @override
  Widget build(BuildContext context) {
    final item = details.item;

    return AlertDialog(
      title: Row(
        children: [
          Expanded(child: Text('Historija: ${item.planName}')),
          IconButton(
            icon: const Icon(Icons.close),
            tooltip: 'Zatvori',
            onPressed: () => Navigator.of(context).pop(),
          ),
        ],
      ),
      content: SizedBox(
        width: _width,
        child: details.history.isEmpty
            ? const Text('Status plana još nije mijenjan.')
            : ListView(
                shrinkWrap: true,
                children: [
                  for (final change in details.history)
                    ListTile(
                      title: Text(
                        '${ClientPlanStatuses.label(change.fromStatus)} → '
                        '${ClientPlanStatuses.label(change.toStatus)}',
                      ),
                      subtitle: Text(
                        [
                          '${change.changedByName} · '
                              '${formatDateTime(change.changedAt)}',
                          if (change.reason != null) 'Razlog: ${change.reason}',
                        ].join('\n'),
                      ),
                      isThreeLine: change.reason != null,
                    ),
                ],
              ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('Zatvori'),
        ),
      ],
    );
  }
}
