import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'reference_data_labels.dart';
import 'reference_item_dialog.dart';

/// Search, add, edit and delete for one kind of reference data.
class ReferenceDataScreen extends StatefulWidget {
  const ReferenceDataScreen({
    super.key,
    required this.service,
    required this.labels,
    this.usageScreenBuilder,
  });

  final ReferenceDataService service;
  final ReferenceDataLabels labels;

  /// Builds the page that lists the records using an item. Without it the
  /// usage count is plain text.
  final Widget Function(ReferenceItem item)? usageScreenBuilder;

  @override
  State<ReferenceDataScreen> createState() => _ReferenceDataScreenState();
}

class _ReferenceDataScreenState extends State<ReferenceDataScreen> {
  static const _pageSize = 15;
  static const _searchDelay = Duration(milliseconds: 350);

  final _search = TextEditingController();
  Timer? _searchTimer;

  PagedResult<ReferenceItem>? _result;
  String? _error;
  bool _isLoading = true;
  bool _isDeleting = false;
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
      var result = await widget.service.list(
        page: _page,
        pageSize: _pageSize,
        search: _search.text,
      );
      // The last item of the last page was deleted.
      if (result.items.isEmpty && _page > 1) {
        _page = result.totalPages < 1 ? 1 : result.totalPages;
        result = await widget.service.list(
          page: _page,
          pageSize: _pageSize,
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
    _searchTimer = Timer(_searchDelay, () {
      _page = 1;
      _load();
    });
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  Future<void> _openDialog([ReferenceItem? item]) async {
    final saved = await showDialog<ReferenceItem>(
      context: context,
      barrierDismissible: false,
      builder: (_) => ReferenceItemDialog(
        service: widget.service,
        labels: widget.labels,
        item: item,
      ),
    );
    if (saved == null || !mounted) {
      return;
    }

    if (item == null) {
      // The list is newest first, so a cleared search and the first page show the new item on top.
      _search.clear();
      _page = 1;
    }
    _showMessage(
      ReferenceDataLabels.fill(
        item == null ? widget.labels.created : widget.labels.updated,
        name: saved.name,
      ),
    );
    await _load();
  }

  Future<void> _delete(ReferenceItem item) async {
    final confirmed = await showConfirmDialog(
      context,
      title: widget.labels.deleteTitle,
      message: ReferenceDataLabels.fill(
        widget.labels.deleteMessage,
        name: item.name,
      ),
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isDeleting = true);
    try {
      await widget.service.delete(item.id);
      if (!mounted) {
        return;
      }
      _showMessage(
        ReferenceDataLabels.fill(widget.labels.deleted, name: item.name),
      );
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
        await _load();
      }
    } finally {
      if (mounted) {
        setState(() => _isDeleting = false);
      }
    }
  }

  void _goToPage(int page) {
    _page = page;
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final labels = widget.labels;

    return Scaffold(
      appBar: PageAppBar(title: labels.title),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                SizedBox(
                  width: 320,
                  child: TextField(
                    controller: _search,
                    decoration: InputDecoration(
                      labelText: 'Pretraga po nazivu',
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
                const Spacer(),
                FilledButton.icon(
                  onPressed: () => _openDialog(),
                  icon: const Icon(Icons.add),
                  label: Text(labels.addButton),
                ),
              ],
            ),
            const SizedBox(height: 16),
            Expanded(child: _buildBody(theme)),
            _buildPager(),
          ],
        ),
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    final result = _result;
    final error = _error;

    if (error != null) {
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
          _search.text.trim().isEmpty
              ? 'Nema unesenih zapisa.'
              : 'Nijedan zapis ne odgovara pretrazi.',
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
            itemBuilder: (_, index) => _buildRow(result.items[index], theme),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(ReferenceItem item, ThemeData theme) {
    final labels = widget.labels;
    final deleteReason = item.isInUse
        ? ReferenceDataLabels.fill(labels.usedInReason, count: item.usageCount)
        : _isDeleting
        ? 'Brisanje je u toku.'
        : null;

    return ListTile(
      title: Text(item.name),
      subtitle: _buildUsage(item),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          IconButton(
            icon: const Icon(Icons.edit_outlined),
            tooltip: 'Izmijeni',
            onPressed: () => _openDialog(item),
          ),
          IconButton(
            icon: const Icon(Icons.delete_outline),
            tooltip: deleteReason ?? 'Obriši',
            onPressed: deleteReason == null ? () => _delete(item) : null,
          ),
        ],
      ),
    );
  }

  Widget _buildUsage(ReferenceItem item) {
    final text = '${widget.labels.usageColumn}: ${item.usageCount}';
    final builder = widget.usageScreenBuilder;
    if (builder == null || !item.isInUse) {
      return Text(text);
    }

    return Align(
      alignment: Alignment.centerLeft,
      child: Tooltip(
        message: 'Prikaži vježbe koje koriste „${item.name}”.',
        child: InkWell(
          onTap: () =>
              Navigator.of(context)
                  .push<void>(MaterialPageRoute(builder: (_) => builder(item))),
          child: Text(
            text,
            style: TextStyle(
              color: Theme.of(context).colorScheme.primary,
              decoration: TextDecoration.underline,
            ),
          ),
        ),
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
