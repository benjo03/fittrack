import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'date_time_picker.dart';
import 'image_picker.dart';
import 'news_form_page.dart';

/// Search, add, edit and delete news ("Vijesti"). Items that are not yet
/// published are marked "Zakazano".
class NewsScreen extends StatefulWidget {
  const NewsScreen({
    super.key,
    required this.service,
    this.pickImage = pickNewsImageFile,
    this.pickDateTime = pickLocalDateTime,
  });

  final NewsService service;
  final ImagePicker pickImage;
  final DateTimePicker pickDateTime;

  @override
  State<NewsScreen> createState() => _NewsScreenState();
}

class _NewsScreenState extends State<NewsScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _thumbnailWidth = 96.0;
  static const _thumbnailHeight = 54.0;

  final _search = TextEditingController();
  Timer? _searchTimer;

  PagedResult<NewsListItem>? _result;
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

  Future<void> _openForm([NewsListItem? item]) async {
    NewsDetails? existing;
    if (item != null) {
      // The list carries only the start of the text, so the full item is read first.
      setState(() => _isBusy = true);
      try {
        existing = await widget.service.details(item.id);
      } on ApiException catch (error) {
        if (mounted) {
          _showMessage(error.message);
          await _load();
        }
        return;
      } finally {
        if (mounted) {
          setState(() => _isBusy = false);
        }
      }
      if (!mounted) {
        return;
      }
    }

    final saved = await Navigator.of(context).push<NewsDetails>(
      MaterialPageRoute(
        builder: (_) => NewsFormPage(
          service: widget.service,
          pickImage: widget.pickImage,
          pickDateTime: widget.pickDateTime,
          news: existing,
        ),
      ),
    );
    if (!mounted) {
      return;
    }

    if (saved != null) {
      if (item == null) {
        // Newest publish time first, so a cleared search and the first page show the new item on top.
        _search.clear();
        _page = 1;
      }
      _showMessage(
        item != null
            ? 'Vijest je izmijenjena.'
            : saved.isScheduled
            ? 'Vijest je zakazana za ${formatDateTime(saved.publishedAt)}.'
            : 'Vijest je objavljena.',
      );
    }
    // Also after closing without saving: a failed image upload can leave a saved item behind.
    await _load();
  }

  Future<void> _delete(NewsListItem item) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Obrisati vijest?',
      message:
          'Vijest „${item.title}” i njena slika bit će trajno obrisani. '
          'Ova radnja se ne može poništiti.',
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isBusy = true);
    try {
      await widget.service.delete(item.id);
      if (!mounted) {
        return;
      }
      _showMessage('Vijest je obrisana.');
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
        await _load();
      }
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
  }

  void _goToPage(int page) {
    _page = page;
    _load();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: const PageAppBar(title: 'Vijesti'),
    body: Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Wrap(
            spacing: 16,
            runSpacing: 12,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              SizedBox(
                width: 280,
                child: TextField(
                  controller: _search,
                  decoration: InputDecoration(
                    labelText: 'Pretraga po naslovu',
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
              Tooltip(
                message: _isBusy ? 'Radnja je u toku.' : '',
                child: FilledButton.icon(
                  onPressed: _isBusy ? null : () => _openForm(),
                  icon: const Icon(Icons.add),
                  label: const Text('Dodaj vijest'),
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
          _search.text.trim().isNotEmpty
              ? 'Nijedna vijest ne odgovara pretrazi.'
              : 'Još nema objavljenih vijesti.',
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
            itemBuilder: (_, index) => _buildRow(theme, result.items[index]),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(ThemeData theme, NewsListItem item) {
    final busyReason = _isBusy ? 'Radnja je u toku.' : null;

    return ListTile(
      key: ValueKey('news-${item.id}'),
      contentPadding: const EdgeInsets.symmetric(vertical: 8, horizontal: 8),
      leading: NewsImage(
        service: widget.service,
        imageUrl: item.imageUrl,
        width: _thumbnailWidth,
        height: _thumbnailHeight,
      ),
      title: Text(item.title),
      subtitle: Text(
        '${formatDateTime(item.publishedAt)}\n'
        '${item.excerpt}',
        maxLines: 3,
        overflow: TextOverflow.ellipsis,
      ),
      isThreeLine: true,
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (item.isScheduled)
            Padding(
              padding: const EdgeInsets.only(right: 8),
              child: Chip(
                key: ValueKey('scheduled-${item.id}'),
                label: const Text('Zakazano'),
                avatar: const Icon(Icons.schedule, size: 18),
              ),
            ),
          IconButton(
            icon: const Icon(Icons.edit_outlined),
            tooltip: busyReason ?? 'Izmijeni',
            onPressed: busyReason == null ? () => _openForm(item) : null,
          ),
          IconButton(
            icon: const Icon(Icons.delete_outline),
            tooltip: busyReason ?? 'Obriši',
            onPressed: busyReason == null ? () => _delete(item) : null,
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
