import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/news_details_page.dart';
import '../screens/news_list_page.dart';
import 'news_card.dart';

/// "Najnovije vijesti" on the home screen: the newest items and a link to all of them.
class LatestNewsSection extends StatefulWidget {
  const LatestNewsSection({super.key, required this.service});

  static const shownCount = 3;

  final NewsService service;

  @override
  State<LatestNewsSection> createState() => _LatestNewsSectionState();
}

class _LatestNewsSectionState extends State<LatestNewsSection> {
  List<NewsListItem>? _items;
  String? _error;
  bool _isLoading = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final result = await widget.service.list(
        page: 1,
        pageSize: LatestNewsSection.shownCount,
      );
      if (mounted) {
        setState(() => _items = result.items);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isLoading = false);
      }
    }
  }

  void _openAll() => Navigator.of(context).push(
    MaterialPageRoute<void>(
      builder: (_) => NewsListPage(service: widget.service),
    ),
  );

  void _open(NewsListItem item) => Navigator.of(context).push(
    MaterialPageRoute<void>(
      builder: (_) => NewsDetailsPage(
        service: widget.service,
        id: item.id,
        title: item.title,
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final items = _items;
    final error = _error;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                'Najnovije vijesti',
                style: theme.textTheme.titleLarge,
              ),
            ),
            IconButton(
              icon: const Icon(Icons.refresh),
              tooltip: _isLoading ? 'Učitavanje je u toku.' : 'Osvježi vijesti',
              onPressed: _isLoading ? null : _load,
            ),
          ],
        ),
        if (error != null)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 8),
            child: Text(
              error,
              style: theme.textTheme.bodyMedium?.copyWith(
                color: theme.colorScheme.error,
              ),
            ),
          )
        else if (items == null)
          const Padding(
            padding: EdgeInsets.all(16),
            child: Center(child: CircularProgressIndicator()),
          )
        else if (items.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 8),
            child: Text('Još nema vijesti.'),
          )
        else ...[
          for (final item in items)
            NewsCard(
              service: widget.service,
              item: item,
              onTap: () => _open(item),
            ),
          Align(
            alignment: Alignment.centerRight,
            child: TextButton(
              onPressed: _openAll,
              child: const Text('Sve vijesti'),
            ),
          ),
        ],
      ],
    );
  }
}
