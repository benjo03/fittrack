import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'reject_reason_dialog.dart';

/// Pending, verified and rejected trainers, with search and the decision buttons.
class TrainerVerificationsScreen extends StatefulWidget {
  const TrainerVerificationsScreen({
    super.key,
    required this.service,
    this.focus,
  });

  final TrainerVerificationService service;

  /// A request to single out, from a notification: it opens on its tab, pinned
  /// to the top of the first page and highlighted, until the admin changes the
  /// tab, the search or decides. The admin opens the decision as usual.
  final TrainerVerification? focus;

  @override
  State<TrainerVerificationsScreen> createState() =>
      _TrainerVerificationsScreenState();
}

class _TrainerVerificationsScreenState extends State<TrainerVerificationsScreen>
    with SingleTickerProviderStateMixin {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);

  static const _tabs = [
    (TrainerVerificationStatuses.pending, 'Na čekanju'),
    (TrainerVerificationStatuses.verified, 'Verifikovani'),
    (TrainerVerificationStatuses.rejected, 'Odbijeni'),
  ];

  late final _tabController = TabController(
    length: _tabs.length,
    vsync: this,
    initialIndex: _initialTab,
  )..addListener(_onTabChanged);
  final _search = TextEditingController();
  Timer? _searchTimer;

  late TrainerVerification? _pinned = widget.focus;
  PagedResult<TrainerVerification>? _result;
  String? _error;
  bool _isLoading = true;
  bool _isDeciding = false;
  int _page = 1;
  int _loadCount = 0;

  int get _initialTab {
    final index = _tabs.indexWhere((tab) => tab.$1 == widget.focus?.status);
    return index < 0 ? 0 : index;
  }

  String get _status => _tabs[_tabController.index].$1;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _searchTimer?.cancel();
    _tabController.dispose();
    _search.dispose();
    super.dispose();
  }

  void _onTabChanged() {
    if (!_tabController.indexIsChanging) {
      _restartFromFirstPage();
    }
  }

  Future<void> _load() async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      var result = await widget.service.list(
        page: _page,
        pageSize: _pageSize,
        status: _status,
        search: _search.text,
      );
      // The last request of the last page was decided.
      if (result.items.isEmpty && _page > 1) {
        _page = result.totalPages < 1 ? 1 : result.totalPages;
        result = await widget.service.list(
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

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, _restartFromFirstPage);
  }

  void _restartFromFirstPage() {
    _pinned = null;
    _page = 1;
    _result = null;
    _load();
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  Future<void> _verify(TrainerVerification request) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Verifikacija trenera',
      message:
          'Da li ste sigurni da želite verifikovati trenera '
          '${request.trainerName}? Trener će dobiti e-mail.',
      confirmLabel: 'Verifikuj',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isDeciding = true);
    try {
      await widget.service.verify(request.id);
      _pinned = null;
      if (mounted) {
        _showMessage('Trener ${request.trainerName} je verifikovan.');
      }
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isDeciding = false);
        await _load();
      }
    }
  }

  Future<void> _reject(TrainerVerification request) async {
    final rejected = await showRejectReasonDialog(
      context,
      trainerName: request.trainerName,
      onReject: (reason) => widget.service.reject(request.id, reason),
    );
    if (!mounted) {
      return;
    }
    if (rejected) {
      _pinned = null;
      _showMessage('Trener ${request.trainerName} je odbijen.');
    }
    // Also after closing: another admin may have decided in the meantime.
    await _load();
  }

  void _goToPage(int page) {
    _page = page;
    _load();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Verifikacija trenera'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            TabBar(
              controller: _tabController,
              tabs: [for (final tab in _tabs) Tab(text: tab.$2)],
            ),
            const SizedBox(height: 16),
            Align(
              alignment: Alignment.centerLeft,
              child: SizedBox(
                width: 320,
                child: TextField(
                  controller: _search,
                  decoration: InputDecoration(
                    labelText:
                        'Pretraga po imenu, korisničkom imenu ili e-mailu',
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
    final pinned = _page == 1 ? _pinned : null;
    final rows = [
      ?pinned,
      ...result.items.where((item) => item.id != pinned?.id),
    ];
    if (rows.isEmpty) {
      return Center(
        child: Text(
          _search.text.trim().isNotEmpty
              ? 'Nijedan trener ne odgovara pretrazi.'
              : 'Nema trenera u ovoj grupi.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return Column(
      children: [
        if (_isLoading) const LinearProgressIndicator(),
        Expanded(
          child: ListView.separated(
            itemCount: rows.length,
            separatorBuilder: (_, _) => const Divider(height: 1),
            itemBuilder: (_, index) =>
                _buildRow(rows[index], isPinned: rows[index].id == pinned?.id),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(TrainerVerification request, {required bool isPinned}) {
    final isPending = request.status == TrainerVerificationStatuses.pending;
    final reason = _isDeciding ? 'Odluka se šalje.' : null;
    final lines = [
      '${request.username} · ${request.email}',
      if (request.bio != null) request.bio!,
      'Zahtjev poslan: ${formatDateTime(request.submittedAt)}',
      if (!isPending && request.reviewedAt != null)
        'Odlučio: ${request.reviewedByName ?? 'nepoznato'} · '
            '${formatDateTime(request.reviewedAt!)}',
      if (request.rejectionReason != null)
        'Razlog odbijanja: ${request.rejectionReason}',
    ];

    return ListTile(
      key: ValueKey('verification-${request.id}'),
      tileColor: isPinned
          ? Theme.of(context).colorScheme.primaryContainer
          : null,
      isThreeLine: lines.length > 2,
      title: Text(request.trainerName),
      subtitle: Text(lines.join('\n')),
      trailing: isPending
          ? Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Tooltip(
                  message: reason ?? '',
                  child: OutlinedButton(
                    onPressed: reason == null ? () => _reject(request) : null,
                    child: const Text('Odbij'),
                  ),
                ),
                const SizedBox(width: 8),
                DisabledWithReasonButton(
                  onPressed: () => _verify(request),
                  disabledReason: reason,
                  child: const Text('Verifikuj'),
                ),
              ],
            )
          : null,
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
                ? () => _goToPage(_page - 1)
                : null,
          ),
          Text('Stranica $_page od ${result.totalPages}'),
          IconButton(
            icon: const Icon(Icons.chevron_right),
            tooltip: _page < result.totalPages
                ? 'Sljedeća stranica'
                : 'Ovo je posljednja stranica.',
            onPressed: _page < result.totalPages && !_isLoading
                ? () => _goToPage(_page + 1)
                : null,
          ),
        ],
      ),
    );
  }
}
